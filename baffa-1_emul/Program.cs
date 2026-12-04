// Baffa-1 - emulador fiel ao esquematico (porte C# do baffa1emu) - linha de comando
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace baffa_1_emul
{
    class Program
    {
        static void Usage()
        {
            Console.WriteLine(
                "Baffa-1 - emulador fiel ao esquematico (porte C# .NET 4.5 do baffa1emu)\n" +
                "uso: baffa-1_emul [opcoes]\n" +
                "  --roms DIR          diretorio com rom0..rom14 (padrao: roms)\n" +
                "  --bios ARQ          imagem da BIOS (padrao: bios.obj)\n" +
                "  --disk ARQ          imagem do disco IDE (padrao: data.dsk, se existir)\n" +
                "  --save-disk         grava o disco ao sair se ele foi alterado\n" +
                "  --mkdisk SAIDA ARQ@SETOR [ARQ@SETOR...]  monta uma imagem de disco e sai\n" +
                "  --escape1           liga o fio U_ESCAPE_1 como no desenho (microcodigo Z80)\n" +
                "  --cycles N          para depois de N ciclos de clock\n" +
                "  --until TEXTO       para quando a UART0 imprimir TEXTO\n" +
                "  --input TEXTO       digita TEXTO na UART0 (aceita \\n e \\r)\n" +
                "  --trace-micro       uma linha por micro-ciclo\n" +
                "  --trace-instr       uma linha por instrucao\n" +
                "  --trace-file ARQ    grava os traces em ARQ (padrao: stderr)\n" +
                "  --trace-start N     so liga os traces a partir do ciclo N\n" +
                "  --random-power-on   registradores sem reset comecam com lixo\n" +
                "  --seed N            semente do --random-power-on\n" +
                "  --reset-cycles N    ciclos com RESET pressionado no inicio (padrao 4)\n" +
                "  --no-warn           desliga avisos de temporizacao/contencao\n" +
                "  --stats             mostra contadores ao sair\n" +
                "  --compat-old        IDE igual ao emulador antigo (repouso = 00, DRQ de 513 bytes)\n" +
                "Teclas no modo interativo: Ctrl-] sai, Ctrl-R pressiona RESET.");
        }

        static string Unescape(string s)
        {
            StringBuilder o = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char c = s[++i];
                    o.Append(c == 'n' ? '\n' : c == 'r' ? '\r' : c == 't' ? '\t' : c);
                }
                else o.Append(s[i]);
            }
            return o.ToString();
        }

        static ulong ParseNum(string s)
        {
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return ulong.Parse(s.Substring(2), NumberStyles.HexNumber);
            return ulong.Parse(s, CultureInfo.InvariantCulture);
        }

        static int MkDisk(string[] args, int i)
        {
            if (i >= args.Length) { Usage(); return 1; }
            string outname = args[i++];
            byte[] disk = new byte[0];
            for (; i < args.Length; i++)
            {
                string a = args[i];
                int at = a.LastIndexOf('@');
                if (at < 0) { Console.Error.WriteLine("use ARQ@SETOR: " + a); return 1; }
                string fn = a.Substring(0, at);
                ulong sec = ParseNum(a.Substring(at + 1));
                if (!File.Exists(fn)) { Console.Error.WriteLine("nao abri " + fn); return 1; }
                byte[] d = File.ReadAllBytes(fn);
                long off = (long)sec * 512;
                if (disk.Length < off + d.Length)
                {
                    byte[] nd = new byte[((off + d.Length + 511) / 512) * 512];
                    Buffer.BlockCopy(disk, 0, nd, 0, disk.Length);
                    disk = nd;
                }
                Buffer.BlockCopy(d, 0, disk, (int)off, d.Length);
                Console.WriteLine("{0} -> setor {1} ({2} bytes)", fn, sec, d.Length);
            }
            File.WriteAllBytes(outname, disk);
            Console.WriteLine("{0}: {1} setores", outname, disk.Length / 512);
            return 0;
        }

        static int Main(string[] args)
        {
            string roms = "roms", biosf = "bios.obj", diskf = "data.dsk", until = "", input = "", tracef = null;
            ulong maxCycles = 0, resetCycles = 4, traceStart = 0;
            bool saveDisk = false, stats = false, diskGiven = false;
            Machine m = new Machine();

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                Func<string> next = () =>
                {
                    if (i + 1 >= args.Length) { Usage(); Environment.Exit(1); }
                    return args[++i];
                };
                switch (a)
                {
                    case "--roms": roms = next(); break;
                    case "--bios": biosf = next(); break;
                    case "--disk": diskf = next(); diskGiven = true; break;
                    case "--save-disk": saveDisk = true; break;
                    case "--mkdisk": return MkDisk(args, i + 1);
                    case "--escape1": m.opt.EnableEscape1 = true; break;
                    case "--cycles": maxCycles = ParseNum(next()); break;
                    case "--until": until = Unescape(next()); break;
                    case "--input": input = Unescape(next()); break;
                    case "--trace-micro": m.opt.TraceMicro = true; break;
                    case "--trace-instr": m.opt.TraceInstr = true; break;
                    case "--trace-file": tracef = next(); break;
                    case "--trace-start": traceStart = ParseNum(next()); break;
                    case "--random-power-on": m.opt.RandomPowerOn = true; break;
                    case "--seed": m.opt.Seed = (int)ParseNum(next()); break;
                    case "--reset-cycles": resetCycles = ParseNum(next()); break;
                    case "--no-warn": m.opt.WarnHazards = false; break;
                    case "--stats": stats = true; break;
                    case "--compat-old": m.dev.Ide.Idle = 0x00; m.dev.Ide.Status = 0x00; m.dev.Ide.Extra = 1; break;
                    case "-h": case "--help": Usage(); return 0;
                    default: Console.Error.WriteLine("opcao desconhecida: " + a); Usage(); return 1;
                }
            }

            StreamWriter traceFile = null;
            if (tracef != null)
            {
                traceFile = new StreamWriter(tracef, false, new UTF8Encoding(false), 1 << 16);
                m.opt.TraceOut = traceFile;
            }
            if (!m.LoadMicrocode(roms)) return 1;
            if (!m.LoadBios(biosf)) { Console.Error.WriteLine("nao abri a BIOS " + biosf); return 1; }
            if (!m.LoadDisk(diskf) && diskGiven) { Console.Error.WriteLine("nao abri o disco " + diskf); return 1; }

            StringBuilder tail = new StringBuilder();
            bool stop = false;
            m.dev.Uart0.Tx = delegate (byte c)
            {
                HostConsole.Put(c);
                if (until.Length > 0)
                {
                    tail.Append((char)c);
                    if (tail.Length > until.Length * 4 + 64) tail.Remove(0, tail.Length - until.Length * 2);
                    if (tail.ToString().IndexOf(until, StringComparison.Ordinal) >= 0) stop = true;
                }
            };
            foreach (char c in input) m.dev.Uart0.Rx.Enqueue((byte)c);

            Action<Machine> instrHook = null;
            if (m.opt.TraceInstr)
            {
                instrHook = mm =>
                {
                    State s = mm.s;
                    mm.opt.TraceOut.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "{0,10} PC={1:X4} IR={2:X2} A={3:X2}{4:X2} B={5:X2}{6:X2} C={7:X2}{8:X2} D={9:X2}{10:X2} G={11:X2}{12:X2} " +
                        "SP={13:X2}{14:X2} BP={15:X2}{16:X2} SI={17:X2}{18:X2} DI={19:X2}{20:X2} MSW={21:X2}{22:X2}",
                        mm.Cycles, s.PC, s.IR, s.AH, s.AL, s.BH, s.BL, s.CH, s.CL, s.DH, s.DL, s.GH, s.GL,
                        s.SPH, s.SPL, s.BPH, s.BPL, s.SIH, s.SIL, s.DIH, s.DIL, s.MSWH, s.MSWL));
                };
            }
            bool wantMicro = m.opt.TraceMicro;
            if (traceStart > 0) { m.opt.TraceMicro = false; m.OnInstruction = null; }
            else m.OnInstruction = instrHook;

            m.PowerOn();
            m.SetReset(true);
            for (ulong k = 0; k < resetCycles; k++) m.Cycle();
            m.SetReset(false);

            bool interactive = input.Length == 0 && until.Length == 0 && HostConsole.IsInteractive;
            if (interactive) HostConsole.Open();
            Stopwatch sw = Stopwatch.StartNew();

            while (!stop && (maxCycles == 0 || m.Cycles < maxCycles))
            {
                if (traceStart > 0 && m.Cycles == traceStart)
                {
                    m.opt.TraceMicro = wantMicro;
                    m.OnInstruction = instrHook;
                }
                m.Cycle();
                if (interactive && (m.Cycles & 0x3FF) == 0)
                {
                    byte[] k = HostConsole.PollKey();
                    if (k == null) continue;
                    if (k.Length == 1 && k[0] == 0x1D) break;          // Ctrl-]
                    if (k.Length == 1 && k[0] == 0x12)                 // Ctrl-R
                    {
                        m.SetReset(true);
                        for (int r = 0; r < 4; r++) m.Cycle();
                        m.SetReset(false);
                    }
                    else foreach (byte b in k) m.dev.Uart0.Rx.Enqueue(b);
                }
            }
            if (interactive) HostConsole.Close();
            sw.Stop();

            if (saveDisk && m.dev.Ide.Dirty) m.SaveDisk(diskf);
            if (stats)
            {
                double secs = sw.Elapsed.TotalSeconds;
                Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "\n[stats] {0} ciclos, {1} instrucoes, {2:F2} s, {3:F2} MHz efetivos, {4} avisos",
                    m.Cycles, m.Instructions, secs, secs > 0 ? m.Cycles / secs / 1e6 : 0.0, m.Warnings));
            }
            if (traceFile != null) traceFile.Close();
            Console.Error.Flush();
            return 0;
        }
    }
}
