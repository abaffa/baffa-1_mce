// Baffa-1 - depurador de microcodigo usado pelo editor (baffa1_mce)
// Envolve a Machine: carrega ROMs vindas do editor, roda micro-ciclo a micro-ciclo
// ou instrucao a instrucao e descreve cada passo.
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
using System;
using System.Text;

namespace baffa_1_emul
{
    public sealed class MicrocodeDebugger
    {
        public readonly Machine M = new Machine();

        /// <summary>Descricoes dos passos (arquivo "rom": 16384 x 256 bytes + 256 x 256 bytes de nomes).</summary>
        public byte[] RomDesc;

        /// <summary>Recebe as linhas de log (trilha de micro-ciclos e saida da UART0).</summary>
        public Action<string> Log;

        readonly StringBuilder uartLine = new StringBuilder();
        readonly StringBuilder pending = new StringBuilder();   // linhas acumuladas, entregues de uma vez ao Log

        /// <summary>Micro-ciclos com trilha por chamada de StepInstruction; o resto roda sem trilha.</summary>
        public int TraceLimit = 256;

        public MicrocodeDebugger()
        {
            M.opt.WarnOut = null;
            M.opt.TraceOut = null;
            M.dev.Uart0.Tx = delegate (byte c)
            {
                if (c == '\n' || c == '\r') { FlushUart(); return; }
                uartLine.Append((char)c);
                if (uartLine.Length >= 120) FlushUart();
            };
        }

        void FlushUart()
        {
            if (uartLine.Length == 0) return;
            Emit("UART0> " + uartLine);
            uartLine.Length = 0;
        }

        void Emit(string s) { pending.Append(s).Append("\r\n"); }

        /// <summary>Entrega ao Log o texto acumulado (uma chamada so, para nao travar a interface).</summary>
        public void Flush()
        {
            FlushUart();
            if (pending.Length == 0) return;
            string t = pending.ToString();
            pending.Length = 0;
            if (Log != null) Log(t);
        }

        public bool HasRoms { get; private set; }

        public void LoadRoms(byte[][] roms)
        {
            for (int i = 0; i < Hw.UROM_COUNT && i < roms.Length; i++) M.SetMicrocodeRom(i, roms[i]);
            HasRoms = true;
        }

        public void LoadBios(byte[] code) { M.SetBios(code); }

        /// <summary>Liga a maquina com RESET por 4 ciclos (BIOS e memoria preservadas).</summary>
        public void Reset()
        {
            M.ColdStart(4);
            M.Settle();
        }

        public int CurrentOpcode { get { return M.s.U_AD >> 6; } }
        public int CurrentCycle { get { return M.s.U_AD & 0x3F; } }

        public string StepDescription(int uad)
        {
            if (RomDesc == null || RomDesc.Length < (uad + 1) * 256) return "";
            int len = 0;
            while (len < 256 && RomDesc[uad * 256 + len] != 0) len++;
            return Encoding.GetEncoding(28591).GetString(RomDesc, uad * 256, len).Replace("\r\n", " | ").Replace("\n", " | ");
        }

        public string OpcodeName(int op)
        {
            int b = 0x400000 + op * 256;
            if (RomDesc == null || RomDesc.Length < b + 256) return "";
            int len = 0;
            while (len < 256 && RomDesc[b + len] != 0) len++;
            return Encoding.GetEncoding(28591).GetString(RomDesc, b, len);
        }

        /// <summary>Um micro-ciclo. Retorna a linha de trilha do ciclo executado.</summary>
        public string StepMicro()
        {
            M.Settle();
            ushort uad = M.s.U_AD;
            string line = string.Format("{0,8} {1:X4} [{2:X2}:{3:X2}] Z={4:X2} D={5:X2} A={6:X6} {7}",
                M.Cycles, uad, uad >> 6, uad & 0x3F, M.n.ZBUS, M.n.DATA_BUS, M.n.ADDRESS, M.s.W.Describe());
            string d = StepDescription(uad);
            if (d.Length > 0) line += "   ; " + d;
            M.Cycle();
            M.Settle();
            Emit(line);
            return line;
        }

        /// <summary>Um micro-ciclo com trilha, entregue ao Log.</summary>
        public string Step()
        {
            string l = StepMicro();
            Flush();
            return l;
        }

        /// <summary>Executa ate o proximo despacho de opcode (ou maxCycles).</summary>
        public int StepInstruction(int maxCycles = 2000000)
        {
            int k = 0, same = 0;
            bool waiting = false;
            do
            {
                ushort before = M.s.U_AD;
                if (k < TraceLimit) StepMicro();
                else
                {
                    if (k == TraceLimit) Emit("   ... (sem trilha a partir daqui)");
                    M.Cycle();
                }
                k++;
                // micro-palavra que desvia para si mesma (HALT, espera de interrupcao/DMA): para aqui
                same = M.s.U_AD == before ? same + 1 : 0;
                if (same >= 4) { waiting = true; break; }
            } while (M.s.W.TYP != 3 && k < maxCycles);
            if (waiting) Emit(string.Format("   micro-laco em {0:X4} (espera: HALT, interrupcao ou DMA)", M.s.U_AD));
            M.Settle();
            FlushUart();
            Emit(string.Format("-- {0} ciclo(s); PC={1:X4} IR={2:X2} {3}", k, M.s.PC, M.s.IR, OpcodeName(M.s.IR)));
            Flush();
            return k;
        }

        /// <summary>Roda sem trilha ate maxCycles ou ate o PC chegar em stopPc (se >= 0).</summary>
        public void Run(long maxCycles, int stopPc = -1)
        {
            for (long k = 0; k < maxCycles; k++)
            {
                M.Cycle();
                if (stopPc >= 0 && M.s.W.TYP == 3 && M.s.PC == stopPc) break;
            }
            M.Settle();
            Flush();
        }

        public string MemoryDump(uint start, int length, bool memIo = true)
        {
            StringBuilder sb = new StringBuilder();
            for (int row = 0; row < length; row += 16)
            {
                uint a = (uint)(start + row);
                sb.AppendFormat("{0:X6}: ", a);
                StringBuilder asc = new StringBuilder();
                for (int i = 0; i < 16; i++)
                {
                    byte b = M.PeekMemory(a + (uint)i, memIo);
                    sb.AppendFormat("{0:X2} ", b);
                    asc.Append(b >= 32 && b < 127 ? (char)b : '.');
                }
                sb.Append(' ').Append(asc).Append("\r\n");
            }
            return sb.ToString();
        }
    }
}
