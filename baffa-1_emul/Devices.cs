// Baffa-1 - emulador fiel ao esquematico (porte C# do baffa1emu) - perifericos do barramento de I/O
// Mapa (A4..A6 no 74LS138 de I/O, faixa xxFF80..xxFFFF):
//   FF80 UART0 (16550)  FF90 UART1  FFA0 RTC (M48T02)  FFB0 PIO / POST
//   FFD0 IDE (CF/PATA, 8 bits)  FFE0 TIMER (8253)
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
using System;
using System.Collections.Generic;

namespace baffa_1_emul
{
    public sealed class Uart16550
    {
        public readonly Queue<byte> Rx = new Queue<byte>();   // linha serial do host -> UART
        public Action<byte> Tx;                                // CPU -> terminal
        public byte Ier, Lcr, Mcr, Scr, Dll = 3, Dlm, Fcr;
        public byte Rbr;                                       // FIFO desligada: 1 byte
        public bool Dr;                                        // Data Ready
        public uint CharCycles = 2000;                         // ciclos de clock por caractere
        public uint Wait;

        public byte Read(int reg, bool sideEffect)
        {
            bool dlab = (Lcr & 0x80) != 0;
            switch (reg & 7)
            {
                case 0:
                    if (dlab) return Dll;
                    if (sideEffect) { Dr = false; Wait = CharCycles; }
                    return Rbr;
                case 1: return dlab ? Dlm : Ier;
                case 2: return (byte)((Ier & 1) != 0 && Dr ? 0x04 : 0x01);   // IIR
                case 3: return Lcr;
                case 4: return Mcr;
                case 5: return (byte)(0x60 | (Dr ? 1 : 0));                  // THRE + TEMT, DR
                case 6: return 0xB0;                                         // MSR: CTS, DSR, DCD
                default: return Scr;
            }
        }

        public void Write(int reg, byte v)
        {
            bool dlab = (Lcr & 0x80) != 0;
            switch (reg & 7)
            {
                case 0: if (dlab) Dll = v; else if (Tx != null) Tx(v); break;
                case 1: if (dlab) Dlm = v; else Ier = v; break;
                case 2: Fcr = v; break;
                case 3: Lcr = v; break;
                case 4: Mcr = v; break;
                case 7: Scr = v; break;
            }
        }

        /// <summary>Traz o proximo byte da linha para o RBR, um por tempo de caractere.</summary>
        public void Tick()
        {
            if (Dr) return;
            if (Wait > 0) { Wait--; return; }
            if (Rx.Count > 0) { Rbr = Rx.Dequeue(); Dr = true; }
        }

        public bool Irq { get { return (Ier & 1) != 0 && Dr; } }
    }

    public sealed class Ide
    {
        public byte[] Disk = new byte[0];      // imagem crua, setores de 512 bytes
        public readonly byte[] Reg = new byte[8];
        public byte Idle = 0x50;               // DRDY + DSC em repouso (0x00 no emulador antigo)
        public byte Status = 0x50;
        public uint Extra;                     // bytes extras de DRQ por comando (1 no emulador antigo)
        public uint Pos, Remaining;
        public bool Writing, Dirty, Identifying;
        readonly byte[] ident = new byte[512];

        public uint Lba { get { return (uint)(Reg[3] | (Reg[4] << 8) | (Reg[5] << 16) | ((Reg[6] & 0x0F) << 24)); } }

        void EnsureSize(long size)
        {
            if (Disk.Length >= size) return;
            byte[] d = new byte[size];
            Buffer.BlockCopy(Disk, 0, d, 0, Disk.Length);
            Disk = d;
        }

        public byte Read(int r, bool sideEffect)
        {
            r &= 7;
            if (r == 7) return Status;
            if (r == 1) return 0;                          // sem erro
            if (r == 0)
            {
                if (Identifying && (Status & 0x08) != 0)
                {
                    byte iv = ident[Pos & 511];
                    if (sideEffect)
                    {
                        Pos++;
                        if (--Remaining == 0) { Status = Idle; Identifying = false; }
                    }
                    return iv;
                }
                if ((Status & 0x08) == 0 || Writing) return 0xFF;
                byte v = Pos < Disk.Length ? Disk[Pos] : (byte)0;
                if (sideEffect)
                {
                    Pos++;
                    if (--Remaining == 0) Status = Idle;   // fim do DRQ
                }
                return v;
            }
            return Reg[r];
        }

        public void Write(int r, byte v)
        {
            r &= 7;
            if (r == 0)
            {
                if ((Status & 0x08) != 0 && Writing)
                {
                    EnsureSize(((long)Pos + 512));
                    Disk[Pos++] = v;
                    Dirty = true;
                    if (--Remaining == 0) { Status = Idle; Writing = false; }
                }
                return;
            }
            if (r != 7) { Reg[r] = v; return; }
            switch (v)                                     // comando
            {
                case 0xEC:                                 // IDENTIFY DEVICE (como um cartao CF)
                    BuildIdent();
                    Identifying = true; Writing = false;
                    Pos = 0; Remaining = 512;
                    Status = (byte)(Idle | 0x08);
                    break;
                case 0x20: case 0x21: case 0x30: case 0x31:
                    {
                        Identifying = false;
                        uint n = Reg[2] != 0 ? Reg[2] : 256u;
                        Pos = Lba * 512u;
                        Remaining = n * 512u + Extra;
                        Writing = (v & 0xF0) == 0x30;
                        if (!Writing) EnsureSize((long)Pos + Remaining);
                        Status = (byte)(Idle | 0x08);      // + DRQ
                        break;
                    }
                default:                                   // reset, set feature, sleep...
                    Status = Idle; Remaining = 0; Writing = false;
                    break;
            }
        }

        // Palavras de identificacao de um cartao CF em modo LBA.
        void BuildIdent()
        {
            Array.Clear(ident, 0, ident.Length);
            uint sectors = (uint)(Disk.Length / 512);
            if (sectors == 0) sectors = 1;
            W(0, 0x848A);                                  // assinatura CFA
            uint cyl = sectors / (16 * 63);
            W(1, (ushort)(cyl > 16383 ? 16383 : cyl));
            W(3, 16); W(6, 63);
            Str(10, 10, "BAFFA1-0001");
            Str(23, 4, "1.0");
            Str(27, 20, "Baffa-1 IDE/CF (baffa-1_emul)");
            W(47, 0x0001);
            W(49, 0x0200);                                 // LBA
            W(53, 0x0001);
            W(60, (ushort)(sectors & 0xFFFF)); W(61, (ushort)(sectors >> 16));
            W(83, 0x0004);
        }
        void W(int w, ushort v) { ident[2 * w] = (byte)(v & 0xFF); ident[2 * w + 1] = (byte)(v >> 8); }
        void Str(int w, int n, string s)
        {
            for (int i = 0; i < 2 * n; i++)
            {
                char c = i < s.Length ? s[i] : ' ';
                ident[2 * w + (i ^ 1)] = (byte)c;
            }
        }
    }

    public sealed class Rtc                    // M48T02: FFA0..FFA8 RAM/ctrl, FFA9..FFAF hora (BCD)
    {
        public readonly byte[] Ram = new byte[16];
        public double OffsetSeconds;

        static byte ToBcd(int v) { return (byte)(((v / 10) << 4) | (v % 10)); }
        static int FromBcd(byte v) { return (v >> 4) * 10 + (v & 0x0F); }

        public byte Read(int r)
        {
            r &= 15;
            if (r < 9) return Ram[r];
            DateTime t = DateTime.Now.AddSeconds(OffsetSeconds);
            switch (r)
            {
                case 9: return ToBcd(t.Second);
                case 10: return ToBcd(t.Minute);
                case 11: return ToBcd(t.Hour);
                case 12: return ToBcd((int)t.DayOfWeek);
                case 13: return ToBcd(t.Day);
                case 14: return ToBcd(t.Month);
                default: return ToBcd(t.Year % 100);
            }
        }

        public void Write(int r, byte v)
        {
            r &= 15;
            if (r < 9) { Ram[r] = v; return; }
            DateTime now = DateTime.Now;
            DateTime t = now.AddSeconds(OffsetSeconds);
            int x = FromBcd(v);
            int sec = t.Second, min = t.Minute, hour = t.Hour, day = t.Day, mon = t.Month, year = t.Year;
            switch (r)
            {
                case 9: sec = x; break;
                case 10: min = x; break;
                case 11: hour = x; break;
                case 12: return;
                case 13: day = x; break;
                case 14: mon = x; break;
                default: year = 2000 + x; break;
            }
            try
            {
                DateTime n = new DateTime(year, Math.Max(1, Math.Min(12, mon)), 1, Math.Min(23, hour), Math.Min(59, min), Math.Min(59, sec));
                n = n.AddDays(Math.Max(1, day) - 1);
                OffsetSeconds = (n - now).TotalSeconds;
            }
            catch (ArgumentException) { }
        }
    }

    public sealed class Timer8253               // modelo simples: contadores livres
    {
        public readonly ushort[] Count = new ushort[3], Reload = new ushort[3];
        public byte Ctrl;
        readonly bool[] loNext = { true, true, true };

        public byte Read(int r)
        {
            r &= 3;
            if (r == 3) return Ctrl;
            return (byte)(Count[r] & 0xFF);
        }

        public void Write(int r, byte v)
        {
            r &= 3;
            if (r == 3) { Ctrl = v; int c = (v >> 6) & 3; if (c < 3) loNext[c] = true; return; }
            if (loNext[r]) Reload[r] = (ushort)((Reload[r] & 0xFF00) | v);
            else Reload[r] = (ushort)((Reload[r] & 0x00FF) | (v << 8));
            loNext[r] = !loNext[r];
            Count[r] = Reload[r];
        }

        public void Tick()
        {
            for (int i = 0; i < 3; i++) Count[i] = Count[i] != 0 ? (ushort)(Count[i] - 1) : Reload[i];
        }
    }

    public sealed class Devices
    {
        public readonly Uart16550 Uart0 = new Uart16550(), Uart1 = new Uart16550();
        public readonly Ide Ide = new Ide();
        public readonly Rtc Rtc = new Rtc();
        public readonly Timer8253 Timer = new Timer8253();
        public byte Post;
        public readonly byte[] Pio = new byte[4];

        /// <summary>Leitura combinacional (sem efeito colateral) ou com efeito (fim do RD).</summary>
        public byte Read(int sel, uint addr, bool sideEffect)
        {
            int r = (int)(addr & 0x0F);
            switch (sel)
            {
                case 0: return Uart0.Read(r, sideEffect);
                case 1: return Uart1.Read(r, sideEffect);
                case 2: return Rtc.Read(r);
                case 3: return r < 4 ? Pio[r] : (byte)0;
                case 5: return Ide.Read(r, sideEffect);
                case 6: return Timer.Read(r);
                default: return 0x00;                      // sem dispositivo: pull-down
            }
        }

        public void Write(int sel, uint addr, byte v)
        {
            int r = (int)(addr & 0x0F);
            switch (sel)
            {
                case 0: Uart0.Write(r, v); break;
                case 1: Uart1.Write(r, v); break;
                case 2: Rtc.Write(r, v); break;
                case 3: if (r < 4) Pio[r] = v; if (r == 0) Post = v; break;
                case 5: Ide.Write(r, v); break;
                case 6: Timer.Write(r, v); break;
            }
        }

        /// <summary>Linhas INT_REQ_0..7 (nivel). UART0 na INT_REQ_7, como no kernel do Sol-1.</summary>
        public byte IrqLines() { return (byte)(Uart0.Irq ? 0x80 : 0x00); }
    }
}
