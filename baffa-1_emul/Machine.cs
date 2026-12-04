// Baffa-1 - emulador fiel ao esquematico (porte C# do baffa1emu) - estado, redes e escalonador
//
// Um ciclo de clock tem duas bordas:
//   subida de BUF_CLK (e CLK): U_ADDRESS, IR, U_FLAGS, MSW_H, MSW_L, G, registradores 74LS377,
//       PTB, INT_STATUS_REG, INT_CODE_REG. Todos amostram as redes ao mesmo tempo
//       (le-se de uma copia do estado anterior e grava-se no novo).
//   subida de ~BUF_CLK (descida de CLK): fim dos pulsos RD/WR/WE da palavra atual;
//       o pipeline (IC_RO01..15) carrega ROM[U_AD].
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
using System;
using System.IO;

namespace baffa_1_emul
{
    public static class Hw
    {
        public const int UROM_WORDS = 16384;     // 27512 com A14/A15 em GND -> 16K usados
        public const int UROM_COUNT = 15;        // ROM0..ROM14
        public const int BIOS_SIZE = 32768;      // 27512 com A15 em GND
        public const int LOWMEM_SIZE = 32768;    // CY62256
        public const int HIGHMEM_CHIPS = 8;      // AS6C4008 x 8
        public const int HIGHMEM_CHIP = 524288;  // 512K cada -> 4 MB
        public const int PAGETABLE_SIZE = 8192;  // CY62256 com A13/A14 em GND

        // Bits do MSW_L (REG_STATUS)
        public const int MSWL_DMA_ACK = 0, MSWL_INTERRUPT_ENABLE = 1, MSWL_CPU_MODE = 2, MSWL_PAGING_EN = 3,
                         MSWL_HALT = 4, MSWL_DISPLAY_REG_LOAD = 5, MSWL_14 = 6, MSWL_DIR = 7;
        // Bits do MSW_H (REG_FLAGS) e do U_FLAGS
        public const int F_ZF = 0, F_CF = 1, F_SF = 2, F_OF = 3;
    }

    /// <summary>Tudo o que e guardado em flip-flops. Cada campo corresponde a um CI do esquematico.</summary>
    public sealed class State
    {
        // Controller (folha 1)
        public ushort U_AD;                      // IC_U_ADDRESS_01/02 (74273), 14 bits
        public readonly Microword W = new Microword();   // IC_RO01..IC_RO15 - pipeline
        public byte IR;                          // REG_IR (74LS377)
        // ALU (folha 2)
        public byte U_FLAGS, MSWH, MSWL, GL, GH;
        // Registers (folha 3) - todos 74LS377
        public byte AL, AH, BL, BH, CL, CH, DL, DH;
        public byte BPL, BPH, SPL, SPH, SSPL, SSPH;
        public byte SIL, SIH, DIL, DIH, PCL, PCH;
        public byte TDRL, TDRH, MARL, MARH, MDRL, MDRH;
        public byte INT_MASKS;
        // Memory/BIOS (folha 4)
        public byte PTB;
        // Interrupts/Clk (folha 5)
        public byte INT_FF, INT_STATUS, INT_CODE;

        public ushort PC { get { return (ushort)(PCH << 8 | PCL); } }
        public ushort MAR { get { return (ushort)(MARH << 8 | MARL); } }

        public void CopyTo(State d)
        {
            d.U_AD = U_AD; d.W.CopyFrom(W); d.IR = IR;
            d.U_FLAGS = U_FLAGS; d.MSWH = MSWH; d.MSWL = MSWL; d.GL = GL; d.GH = GH;
            d.AL = AL; d.AH = AH; d.BL = BL; d.BH = BH; d.CL = CL; d.CH = CH; d.DL = DL; d.DH = DH;
            d.BPL = BPL; d.BPH = BPH; d.SPL = SPL; d.SPH = SPH; d.SSPL = SSPL; d.SSPH = SSPH;
            d.SIL = SIL; d.SIH = SIH; d.DIL = DIL; d.DIH = DIH; d.PCL = PCL; d.PCH = PCH;
            d.TDRL = TDRL; d.TDRH = TDRH; d.MARL = MARL; d.MARH = MARH; d.MDRL = MDRL; d.MDRH = MDRH;
            d.INT_MASKS = INT_MASKS; d.PTB = PTB; d.INT_FF = INT_FF; d.INT_STATUS = INT_STATUS; d.INT_CODE = INT_CODE;
        }

        /// <summary>Nomes aceitos por Get/Set (para o depurador e o editor de microcodigo).</summary>
        public static readonly string[] RegisterNames = {
            "AL", "AH", "BL", "BH", "CL", "CH", "DL", "DH", "GL", "GH",
            "BPL", "BPH", "SPL", "SPH", "SSPL", "SSPH", "SIL", "SIH", "DIL", "DIH", "PCL", "PCH",
            "TDRL", "TDRH", "MARL", "MARH", "MDRL", "MDRH", "MSWL", "MSWH", "PTB", "INT_MASKS",
            "IR", "U_FLAGS", "INT_STATUS", "INT_CODE" };

        public byte Get(string name)
        {
            switch (name.ToUpperInvariant())
            {
                case "AL": return AL; case "AH": return AH; case "BL": return BL; case "BH": return BH;
                case "CL": return CL; case "CH": return CH; case "DL": return DL; case "DH": return DH;
                case "GL": return GL; case "GH": return GH;
                case "BPL": return BPL; case "BPH": return BPH; case "SPL": return SPL; case "SPH": return SPH;
                case "SSPL": return SSPL; case "SSPH": return SSPH; case "SIL": return SIL; case "SIH": return SIH;
                case "DIL": return DIL; case "DIH": return DIH; case "PCL": return PCL; case "PCH": return PCH;
                case "TDRL": return TDRL; case "TDRH": return TDRH; case "MARL": return MARL; case "MARH": return MARH;
                case "MDRL": return MDRL; case "MDRH": return MDRH; case "MSWL": return MSWL; case "MSWH": return MSWH;
                case "PTB": return PTB; case "INT_MASKS": return INT_MASKS; case "IR": return IR;
                case "U_FLAGS": return U_FLAGS; case "INT_STATUS": return INT_STATUS; case "INT_CODE": return INT_CODE;
            }
            throw new ArgumentException("registrador desconhecido: " + name);
        }

        public void Set(string name, byte v)
        {
            switch (name.ToUpperInvariant())
            {
                case "AL": AL = v; break; case "AH": AH = v; break; case "BL": BL = v; break; case "BH": BH = v; break;
                case "CL": CL = v; break; case "CH": CH = v; break; case "DL": DL = v; break; case "DH": DH = v; break;
                case "GL": GL = v; break; case "GH": GH = v; break;
                case "BPL": BPL = v; break; case "BPH": BPH = v; break; case "SPL": SPL = v; break; case "SPH": SPH = v; break;
                case "SSPL": SSPL = v; break; case "SSPH": SSPH = v; break; case "SIL": SIL = v; break; case "SIH": SIH = v; break;
                case "DIL": DIL = v; break; case "DIH": DIH = v; break; case "PCL": PCL = v; break; case "PCH": PCH = v; break;
                case "TDRL": TDRL = v; break; case "TDRH": TDRH = v; break; case "MARL": MARL = v; break; case "MARH": MARH = v; break;
                case "MDRL": MDRL = v; break; case "MDRH": MDRH = v; break; case "MSWL": MSWL = v; break; case "MSWH": MSWH = v; break;
                case "PTB": PTB = v; break; case "INT_MASKS": INT_MASKS = v; break; case "IR": IR = v; break;
                case "U_FLAGS": U_FLAGS = (byte)(v & 0x0F); break; case "INT_STATUS": INT_STATUS = v; break; case "INT_CODE": INT_CODE = v; break;
                default: throw new ArgumentException("registrador desconhecido: " + name);
            }
        }
    }

    /// <summary>Redes combinacionais, recalculadas a partir do estado a cada fase.</summary>
    public sealed class Nets
    {
        // Controller
        public ushort U_ADDER, U_ADDRESS_IN;
        public byte MUX, FINAL_CONDITION, CONDITION;
        public byte ANY_INTERRUPTION, INT_PENDING, INT_REQUEST, INT_ENCODER;
        // ALU
        public byte W_SRC, W, X, K, Y, CN, ALU_OUTPUT, ALU_CF, ALU_FINAL_CF, SHIFT_IN, ZBUS, ALU_ZF, ALU_OF;
        // Barramento externo / memoria
        public byte BUS_TRISTATE, BUS_RD, BUS_WR, BUS_MEM_IO;
        public byte MEMORY_IO, PAGE_PRESENT, PAGE_WRITEABLE;
        public ushort PT_INDEX, PT_DATA;
        public uint ADDRESS;
        public int IO_SEL = -1;
        public byte DATA_BUS;
        public bool DATA_DRIVEN;
    }

    /// <summary>Painel (folha 6): chaves e estado do operador.</summary>
    public sealed class Panel
    {
        public byte RegSel;
        public uint Address;
        public byte Data, Rd, Wr, MemIo = 1, DmaReq, Wait, ExtInput;
    }

    /// <summary>Opcoes de execucao.</summary>
    public sealed class Options
    {
        public bool TraceMicro, TraceInstr;
        public bool WarnHazards = true;
        public bool RandomPowerOn;
        public int Seed = 1;
        /// <summary>
        /// U_ESCAPE_1 (ROM10 bit 7 -> IC_SEQ_03 pino 11). No desenho o sinal entra no bit 5 do micro-endereco
        /// no post-fetch; na placa montada o fio nao existe. Falso = placa montada (padrao);
        /// verdadeiro = como no desenho (necessario para o microcodigo Z80).
        /// </summary>
        public bool EnableEscape1;
        public TextWriter TraceOut = Console.Error;
        public TextWriter WarnOut = Console.Error;
    }

    public sealed partial class Machine
    {
        public State s = new State();
        public readonly Nets n = new Nets();
        public readonly Panel panel = new Panel();
        public readonly Options opt = new Options();
        public readonly Devices dev = new Devices();

        public readonly byte[][] urom = new byte[Hw.UROM_COUNT][];
        public byte[] bios = new byte[Hw.BIOS_SIZE];
        public readonly byte[] lowmem = new byte[Hw.LOWMEM_SIZE];
        public readonly byte[] highmem = new byte[Hw.HIGHMEM_CHIPS * Hw.HIGHMEM_CHIP];
        public readonly byte[] pt_l = new byte[Hw.PAGETABLE_SIZE], pt_h = new byte[Hw.PAGETABLE_SIZE];

        /// <summary>Chamado a cada post-fetch (despacho de um opcode).</summary>
        public Action<Machine> OnInstruction;

        public ulong Warnings;
        public ulong Cycles { get { return cycleCount; } }
        public ulong Instructions { get { return instrCount; } }
        public bool Reset { get { return reset; } }

        bool reset;
        ulong cycleCount, instrCount;
        byte lastIrqLines;
        readonly State old = new State();      // copia do estado antes da borda

        struct Strobe { public bool On; public int Sel; public uint Addr; public bool Rd, Wr; public byte Data; }
        Strobe pending;

        public Machine()
        {
            for (int i = 0; i < Hw.UROM_COUNT; i++) urom[i] = new byte[Hw.UROM_WORDS];
            for (int i = 0; i < bios.Length; i++) bios[i] = 0xFF;
        }

        // ------------------------------------------------------------------ carga
        public bool LoadMicrocode(string dir)
        {
            for (int i = 0; i < Hw.UROM_COUNT; i++)
            {
                string name = Path.Combine(dir, "rom" + i);
                if (!File.Exists(name)) { Console.Error.WriteLine("nao achei " + name); return false; }
                SetMicrocodeRom(i, File.ReadAllBytes(name));
            }
            return true;
        }

        /// <summary>Carrega uma ROM de microcodigo (so os primeiros 16K de cada 27512 sao vistos).</summary>
        public void SetMicrocodeRom(int i, byte[] data)
        {
            for (int a = 0; a < Hw.UROM_WORDS; a++) urom[i][a] = a < data.Length ? data[a] : (byte)0xFF;
        }

        public bool LoadBios(string file)
        {
            if (!File.Exists(file)) return false;
            SetBios(File.ReadAllBytes(file));
            return true;
        }

        public void SetBios(byte[] d)
        {
            for (int i = 0; i < Hw.BIOS_SIZE; i++) bios[i] = i < d.Length ? d[i] : (byte)0xFF;
        }

        public bool LoadDisk(string file)
        {
            if (!File.Exists(file)) return false;
            dev.Ide.Disk = File.ReadAllBytes(file);
            dev.Ide.Dirty = false;
            return true;
        }

        public bool SaveDisk(string file)
        {
            try { File.WriteAllBytes(file, dev.Ide.Disk); return true; }
            catch (IOException) { return false; }
        }

        // ------------------------------------------------------------------ controle
        public void PowerOn()
        {
            s = new State();
            if (opt.RandomPowerOn)
            {
                // Ao ligar, 74LS377/74LS74 sem reset podem acordar com qualquer valor.
                Random rng = new Random(opt.Seed);
                foreach (string r in State.RegisterNames) s.Set(r, (byte)rng.Next(256));
                s.INT_FF = (byte)rng.Next(256);
                s.U_FLAGS = (byte)rng.Next(16);
                s.U_AD = (ushort)rng.Next(0x4000);
                rng.NextBytes(s.W.Raw);
            }
            s.W.Decode();
            cycleCount = instrCount = 0;
            pending = new Strobe();
            lastIrqLines = dev.IrqLines();
        }

        /// <summary>Chave RESET do painel.</summary>
        public void SetReset(bool asserted)
        {
            reset = asserted;
            if (reset)
            {
                // CLR assincrono dos 74273: pipeline, U_ADDRESS e REG_FLAGS zeram na hora
                Array.Clear(s.W.Raw, 0, Microword.ROMS);
                s.W.Decode();
                s.U_AD = 0;
                s.MSWH = 0;
            }
        }

        /// <summary>Liga, segura o RESET por alguns ciclos e solta.</summary>
        public void ColdStart(int resetCycles = 4)
        {
            PowerOn();
            SetReset(true);
            for (int k = 0; k < resetCycles; k++) Cycle();
            SetReset(false);
        }

        void Warn(string fmt, params object[] args)
        {
            Warnings++;
            if (!opt.WarnHazards || Warnings > 200 || opt.WarnOut == null) return;
            opt.WarnOut.WriteLine(string.Format("[aviso ciclo {0} uAD {1:X4}] ", cycleCount, s.U_AD) + string.Format(fmt, args));
            if (Warnings == 200) opt.WarnOut.WriteLine("[aviso] limite de 200 avisos atingido; os demais so sao contados");
        }

        void Eval()
        {
            MemoryEval();
            IntClkEval();
            RegistersEvalW();
            AluEval();
            ControllerEval();
        }

        void RisingEdge()
        {
            s.CopyTo(old);
            State o = old;
            if (o.W.TYP == 3 && !reset)              // post-fetch: despacho de um opcode
            {
                instrCount++;
                if (OnInstruction != null) OnInstruction(this);
            }
            ControllerRise(o);
            AluRise(o);
            RegistersRise(o);
            if (o.W.PTB_WRT == 0) s.PTB = n.ZBUS;    // PTB (folha 4)
            IntClkRise(o);
        }

        void FallingEdge()
        {
            MemoryFall();
            ControllerFall();
        }

        /// <summary>Um ciclo completo de clock (subida + descida).</summary>
        public void Cycle()
        {
            // ---- metade alta: palavra atual ativa, redes estabilizam
            IntClkIrqLines();
            Eval();

            if (opt.TraceMicro && opt.TraceOut != null)
            {
                opt.TraceOut.WriteLine(string.Format("{0,10} {1:X4} [{2:X2}:{3:X2}] Z={4:X2} D={5:X2}{6} A={7:X6} {8}",
                    cycleCount, s.U_AD, s.U_AD >> 6, s.U_AD & 0x3F, n.ZBUS, n.DATA_BUS, n.DATA_DRIVEN ? "" : "z",
                    n.ADDRESS, s.W.Describe()));
            }
            if (n.BUS_RD != 0 && s.W.MDR_OUT_EN != 0)
                Warn("contencao no DATA_BUS: RD ({0:X6}) e MDR_OUT_EN ao mesmo tempo", n.ADDRESS);

            uint addrBefore = n.ADDRESS;
            ushort ptBefore = n.PT_INDEX;

            // ---- subida de BUF_CLK
            RisingEdge();
            Eval();

            if (n.BUS_WR != 0 && n.ADDRESS != addrBefore)
                Warn("endereco mudou com WR ativo: {0:X6} -> {1:X6} (escrita espuria possivel)", addrBefore, n.ADDRESS);
            if (s.W.PAGTBL_RAM_WE != 0 && n.PT_INDEX != ptBefore)
                Warn("indice da tabela de paginas mudou com WE ativo: {0:X4} -> {1:X4}", ptBefore, n.PT_INDEX);

            // ---- pulso de I/O em andamento (RD/WR de um dispositivo)
            Strobe cur = new Strobe
            {
                On = n.IO_SEL >= 0 && (n.BUS_RD != 0 || n.BUS_WR != 0),
                Sel = n.IO_SEL, Addr = n.ADDRESS, Rd = n.BUS_RD != 0, Wr = n.BUS_WR != 0, Data = n.DATA_BUS
            };

            // ---- subida de ~BUF_CLK
            FallingEdge();
            Eval();

            // O strobe so termina se a palavra nova nao continua o mesmo acesso.
            if (cur.On) pending = cur;
            bool continues = pending.On && n.IO_SEL == pending.Sel && n.ADDRESS == pending.Addr &&
                             (n.BUS_RD != 0) == pending.Rd && (n.BUS_WR != 0) == pending.Wr;
            if (pending.On && !continues)
            {
                if (pending.Wr) dev.Write(pending.Sel, pending.Addr, pending.Data);
                else if (pending.Rd) dev.Read(pending.Sel, pending.Addr, true);
                pending.On = false;
            }

            dev.Timer.Tick();
            dev.Uart0.Tick();
            dev.Uart1.Tick();
            cycleCount++;
        }

        /// <summary>Executa ate o proximo despacho de opcode (post-fetch) ou maxCycles ciclos.</summary>
        public int RunInstruction(int maxCycles = 100000)
        {
            int k = 0;
            do { Cycle(); k++; } while (s.W.TYP != 3 && k < maxCycles);
            return k;
        }

        /// <summary>Recalcula as redes sem avancar o clock (para mostrar o estado atual).</summary>
        public void Settle() { Eval(); }

        // ------------------------------------------------------------------ memoria vista pelo depurador
        public byte PeekMemory(uint addr, bool memIo = true)
        {
            if (memIo)
            {
                ushort a = (ushort)(addr & 0xFFFF);
                if ((a & 0xFF80) == 0xFF80) return 0x00;
                if ((a & 0x8000) != 0) return lowmem[a & 0x7FFF];
                return bios[a & 0x7FFF];
            }
            uint chip = (addr >> 19) & 7;
            return highmem[chip * Hw.HIGHMEM_CHIP + (addr & 0x7FFFF)];
        }

        public void PokeMemory(uint addr, byte v, bool memIo = true)
        {
            if (memIo)
            {
                ushort a = (ushort)(addr & 0xFFFF);
                if ((a & 0xFF80) == 0xFF80) return;
                if ((a & 0x8000) != 0) lowmem[a & 0x7FFF] = v; else bios[a & 0x7FFF] = v;
                return;
            }
            uint chip = (addr >> 19) & 7;
            highmem[chip * Hw.HIGHMEM_CHIP + (addr & 0x7FFFF)] = v;
        }
    }
}
