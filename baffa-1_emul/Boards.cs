// Baffa-1 - emulador fiel ao esquematico (porte C# do baffa1emu) - as cinco placas
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
namespace baffa_1_emul
{
    public sealed partial class Machine
    {
        static byte Bit(int v, int k) { return (byte)((v >> k) & 1); }

        // =====================================================================
        // Controller Board (folha 1)
        //  U_ADDRESS (74273 x2, clock BUF_CLK, CLR = RESET) -> ROM0..ROM14 -> IC_RO01..15
        //  Proximo endereco: 74S153 x7 escolhendo entre
        //      C0 = U_ADDER (74LS283 x4: U_AD + B, B = +1 ou offset com sinal)
        //      C1 = IR*64 + U_ESCAPE_1*32 + U_ESCAPE_0*16     (post-fetch)
        //      C2 = 0x10 (fetch)    C3 = 0x20 (trap)
        // =====================================================================
        void ControllerEval()
        {
            Microword w = s.W;
            int typ0 = w.TYP & 1, typ1 = (w.TYP >> 1) & 1;

            // IC_NAND_CONDA: "if type = branch, and condition = false, then next = +1"
            bool selPlusOne = typ0 != 0 && typ1 == 0 && n.FINAL_CONDITION == 0;
            int bterm;
            if (selPlusOne) bterm = 1;
            else
            {
                bterm = w.U_OFFSET & 0x7F;
                if ((w.U_OFFSET & 0x40) != 0) bterm |= 0x3F80;   // bits altos = copia de U_OFFSET6
            }
            n.U_ADDER = (ushort)((s.U_AD + bterm) & 0x3FFF);

            // IC_AND_CONDA/B/C, IC_OR_CONDB
            int muxB = typ1 & (typ0 ^ 1);
            int muxA = typ1 & (typ0 | ((typ0 ^ 1) & n.ANY_INTERRUPTION));
            n.MUX = (byte)(muxB << 1 | muxA);

            switch (n.MUX)
            {
                case 0: n.U_ADDRESS_IN = n.U_ADDER; break;
                case 1:
                    {
                        int a = s.IR << 6;
                        a |= w.U_ESCAPE_0 << 4;                          // IC_SEQ_03 1C1
                        if (opt.EnableEscape1) a |= w.U_ESCAPE_1 << 5;   // IC_SEQ_03 2C1 (fio do desenho)
                        n.U_ADDRESS_IN = (ushort)a;
                        break;
                    }
                case 2: n.U_ADDRESS_IN = 0x10; break;                    // U_FETCH
                default: n.U_ADDRESS_IN = 0x20; break;                   // U_TRAP
            }
        }

        void ControllerRise(State o)
        {
            s.U_AD = reset ? (ushort)0 : n.U_ADDRESS_IN;
            if (o.W.IR_WRT == 0) s.IR = n.DATA_BUS;                     // REG_IR, G = IR_WRT
        }

        void ControllerFall()
        {
            if (reset) System.Array.Clear(s.W.Raw, 0, Microword.ROMS);
            else
            {
                int a = s.U_AD & 0x3FFF;
                for (int i = 0; i < Hw.UROM_COUNT; i++) s.W.Raw[i] = urom[i][a];
            }
            s.W.Decode();
        }

        // =====================================================================
        // ALU Board (folha 2)
        //  X = ALU_A_SRC5 ? mux(MSW_H, MSW_L, G_L, G_H) : W;  Y = ALU_B_SRC2 ? K : IMM
        //  74S181 x2, Cn = IC_ALU_CF xor ALU_CF_IN_INV; ZBUS = shift/bypass
        //  Condicao: IC_U_CODE_FLAGS -> IC_CMP1/IC_CMP2 -> XOR COND_INV
        // =====================================================================
        void AluEval()
        {
            Microword w = s.W;

            byte wmux2;
            switch (w.ALU_A_SRC & 3)
            {
                case 0: wmux2 = s.MSWH; break;
                case 1: wmux2 = s.MSWL; break;
                case 2: wmux2 = s.GL; break;
                default: wmux2 = s.GH; break;
            }
            n.X = (w.ALU_A_SRC & 0x20) != 0 ? wmux2 : n.W;
            n.Y = (w.ALU_B_SRC & 4) != 0 ? n.K : w.IMM;

            byte cfSrc;
            switch (w.ALU_CF_IN_SRC)
            {
                case 0: cfSrc = 1; break;                                // VCC
                case 1: cfSrc = Bit(s.MSWH, Hw.F_CF); break;
                case 2: cfSrc = Bit(s.U_FLAGS, Hw.F_CF); break;
                default: cfSrc = 0; break;                               // GND
            }
            n.CN = (byte)(cfSrc ^ w.ALU_CF_IN_INV);

            byte cn4;
            n.ALU_OUTPUT = Ttl.Alu181x8(n.X, n.Y, w.ALU_OP, w.ALU_MODE, n.CN, out cn4);
            n.ALU_CF = cn4;
            n.ALU_FINAL_CF = (byte)(n.ALU_CF ^ w.ALU_CF_OUT_INV);

            switch (w.SHIFT_SRC)
            {
                case 0: n.SHIFT_IN = 0; break;
                case 1: n.SHIFT_IN = Bit(s.U_FLAGS, Hw.F_CF); break;
                case 2: n.SHIFT_IN = Bit(s.MSWH, Hw.F_CF); break;
                case 3: n.SHIFT_IN = Bit(n.ALU_OUTPUT, 0); break;
                case 4: n.SHIFT_IN = Bit(n.ALU_OUTPUT, 7); break;
                default: n.SHIFT_IN = 1; break;                          // D5..D7 = VCC
            }

            int o = n.ALU_OUTPUT;
            switch (w.ZBUS_OUT_SRC)
            {
                case 0: n.ZBUS = (byte)o; break;
                case 1: n.ZBUS = (byte)((o >> 1) | (n.SHIFT_IN << 7)); break;
                case 2: n.ZBUS = (byte)((o << 1) | n.SHIFT_IN); break;
                default: n.ZBUS = (byte)(Bit(o, 7) != 0 ? 0xFF : 0x00); break;
            }

            n.ALU_ZF = (byte)(n.ZBUS == 0 ? 1 : 0);

            // ALU_OF: not_add = 0 apenas quando ALU_OP == 1001 (A+B)
            int op = w.ALU_OP;
            int notAdd = (((op & 0x6) == 0) && (op & 8) != 0 && (op & 1) != 0) ? 0 : 1;
            int t = (Bit(n.Y, 7) ^ Bit(n.X, 7)) ^ notAdd;
            n.ALU_OF = (byte)((t == 0 && (Bit(n.X, 7) ^ Bit(n.ZBUS, 7)) != 0) ? 1 : 0);

            // Condicao (saidas dos registradores de flags: valores antes da borda)
            int fl = w.COND_FLAGS_SRC != 0 ? s.U_FLAGS : s.MSWH;
            int zf = Bit(fl, Hw.F_ZF), cf = Bit(fl, Hw.F_CF), sf = Bit(fl, Hw.F_SF), of = Bit(fl, Hw.F_OF);
            int c;
            int sel = w.COND_SEL & 7;
            if ((w.COND_SEL & 8) == 0)
            {
                switch (sel)
                {
                    case 0: c = zf; break;
                    case 1: c = cf; break;
                    case 2: c = sf; break;
                    case 3: c = of; break;
                    case 4: c = sf ^ of; break;
                    case 5: c = (sf ^ of) | zf; break;
                    case 6: c = cf | zf; break;
                    default: c = panel.DmaReq; break;
                }
            }
            else
            {
                switch (sel)
                {
                    case 0: c = Bit(s.MSWL, Hw.MSWL_CPU_MODE); break;
                    case 1: c = panel.Wait; break;
                    case 2: c = n.INT_PENDING; break;
                    case 3: c = panel.ExtInput; break;
                    case 4: c = Bit(s.MSWL, Hw.MSWL_DIR); break;
                    case 5: c = Bit(s.MSWL, Hw.MSWL_DISPLAY_REG_LOAD); break;
                    default: c = 1; break;                               // D6/D7 abertos -> TTL le 1
                }
            }
            n.CONDITION = (byte)c;
            n.FINAL_CONDITION = (byte)(c ^ w.COND_INV);
        }

        void AluRise(State o)
        {
            Microword w = o.W;

            // ---------- U_FLAGS (sem clear)
            int uzf, ucf, usf, uof;
            switch (w.U_ZF_IN_SRC)
            {
                case 0: uzf = Bit(o.U_FLAGS, Hw.F_ZF); break;
                case 1: uzf = n.ALU_ZF; break;
                case 2: uzf = n.ALU_ZF & Bit(o.U_FLAGS, Hw.F_ZF); break;
                default: uzf = 0; break;
            }
            switch (w.U_CF_IN_SRC)
            {
                case 0: ucf = Bit(o.U_FLAGS, Hw.F_CF); break;
                case 1: ucf = n.ALU_FINAL_CF; break;
                case 2: ucf = Bit(n.ALU_OUTPUT, 0); break;
                default: ucf = Bit(n.ALU_OUTPUT, 7); break;
            }
            usf = w.U_SF_IN_SRC != 0 ? Bit(n.ZBUS, 7) : Bit(o.U_FLAGS, Hw.F_SF);
            uof = w.U_OF_IN_SRC != 0 ? n.ALU_OF : Bit(o.U_FLAGS, Hw.F_OF);
            s.U_FLAGS = (byte)(uzf << Hw.F_ZF | ucf << Hw.F_CF | usf << Hw.F_SF | uof << Hw.F_OF);

            // ---------- MSW_H (REG_FLAGS 74273, CLR = RESET)
            int zf, cf, sf, of;
            switch (w.ZF_IN_SRC)
            {
                case 0: zf = Bit(o.MSWH, Hw.F_ZF); break;
                case 1: zf = n.ALU_ZF; break;
                case 2: zf = n.ALU_ZF & Bit(o.MSWH, Hw.F_ZF); break;
                default: zf = Bit(n.ZBUS, 0); break;
            }
            switch (w.CF_IN_SRC)
            {
                case 0: cf = Bit(o.MSWH, Hw.F_CF); break;
                case 1: cf = n.ALU_FINAL_CF; break;
                case 2: cf = Bit(n.ALU_OUTPUT, 0); break;
                case 3: cf = Bit(n.ZBUS, 1); break;
                case 4: cf = Bit(n.ALU_OUTPUT, 7); break;
                default: cf = 0; break;
            }
            switch (w.SF_IN_SRC)
            {
                case 0: sf = Bit(o.MSWH, Hw.F_SF); break;
                case 1: sf = Bit(n.ZBUS, 7); break;
                case 2: sf = 0; break;
                default: sf = Bit(n.ZBUS, 2); break;
            }
            switch (w.OF_IN_SRC)
            {
                case 0: of = Bit(o.MSWH, Hw.F_OF); break;
                case 1: of = n.ALU_OF; break;
                case 2: of = Bit(n.ZBUS, 7); break;
                case 3: of = Bit(n.ZBUS, 3); break;
                case 4: of = Bit(o.U_FLAGS, Hw.F_SF) ^ Bit(n.ZBUS, 7); break;
                default: of = 0; break;
            }
            // IC_FLAGS5: com STATUS_WRT inativo (1) os bits 4..7 recebem ZBUS4..7
            int hi = w.STATUS_WRT != 0 ? (n.ZBUS & 0xF0) : (o.MSWH & 0xF0);
            s.MSWH = reset ? (byte)0 : (byte)(hi | zf << Hw.F_ZF | cf << Hw.F_CF | sf << Hw.F_SF | of << Hw.F_OF);

            // ---------- MSW_L e G (74LS377 sem clear; escrevem tambem durante o RESET)
            if (w.STATUS_WRT == 0) s.MSWL = n.ZBUS;
            if (w.GL_WRT == 0) s.GL = n.ZBUS;
            if (w.GH_WRT == 0) s.GH = n.ZBUS;
        }

        // =====================================================================
        // Registers Board (folha 3)
        //  W_SRC = (BUS_TRISTATE | DISPLAY_REG_LOAD) ? PANEL_REGSEL : ALU_A_SRC[0..4]
        //  K = mux(ALU_B_SRC0..1): MDR_L, MDR_H, TDR_L, TDR_H
        //  SSP acompanha as escritas de SP em modo kernel; MAR <- ZBUS/PC; MDR <- ZBUS/DATA_BUS
        // =====================================================================
        void RegistersEvalW()
        {
            Microword w = s.W;
            n.W_SRC = (byte)((n.BUS_TRISTATE != 0 || w.DISPLAY_REG_LOAD != 0) ? (panel.RegSel & 0x1F) : (w.ALU_A_SRC & 0x1F));
            switch (n.W_SRC)
            {
                case 0: n.W = s.AL; break; case 1: n.W = s.AH; break; case 2: n.W = s.BL; break; case 3: n.W = s.BH; break;
                case 4: n.W = s.CL; break; case 5: n.W = s.CH; break; case 6: n.W = s.DL; break; case 7: n.W = s.DH; break;
                case 8: n.W = s.SPL; break; case 9: n.W = s.SPH; break; case 10: n.W = s.BPL; break; case 11: n.W = s.BPH; break;
                case 12: n.W = s.SIL; break; case 13: n.W = s.SIH; break; case 14: n.W = s.DIL; break; case 15: n.W = s.DIH; break;
                case 16: n.W = s.PCL; break; case 17: n.W = s.PCH; break; case 18: n.W = s.MARL; break; case 19: n.W = s.MARH; break;
                case 20: n.W = s.MDRL; break; case 21: n.W = s.MDRH; break; case 22: n.W = s.TDRL; break; case 23: n.W = s.TDRH; break;
                case 24: n.W = s.SSPL; break; case 25: n.W = s.SSPH; break;
                case 26: n.W = s.INT_CODE; break;        // INT_VECTOR
                case 27: n.W = s.INT_MASKS; break;
                case 28: n.W = s.INT_STATUS; break;
                default: n.W = 0x00; break;              // sem driver
            }
            switch (w.ALU_B_SRC & 3)
            {
                case 0: n.K = s.MDRL; break;
                case 1: n.K = s.MDRH; break;
                case 2: n.K = s.TDRL; break;
                default: n.K = s.TDRH; break;
            }
        }

        void RegistersRise(State o)
        {
            Microword w = o.W;
            byte z = n.ZBUS;
            if (w.AL_WRT == 0) s.AL = z;
            if (w.AH_WRT == 0) s.AH = z;
            if (w.BL_WRT == 0) s.BL = z;
            if (w.BH_WRT == 0) s.BH = z;
            if (w.CL_WRT == 0) s.CL = z;
            if (w.CH_WRT == 0) s.CH = z;
            if (w.DL_WRT == 0) s.DL = z;
            if (w.DH_WRT == 0) s.DH = z;
            if (w.BPL_WRT == 0) s.BPL = z;
            if (w.BPH_WRT == 0) s.BPH = z;
            if (w.SIL_WRT == 0) s.SIL = z;
            if (w.SIH_WRT == 0) s.SIH = z;
            if (w.DIL_WRT == 0) s.DIL = z;
            if (w.DIH_WRT == 0) s.DIH = z;
            if (w.PCL_WRT == 0) s.PCL = z;
            if (w.PCH_WRT == 0) s.PCH = z;
            if (w.TDRL_WRT == 0) s.TDRL = z;
            if (w.TDRH_WRT == 0) s.TDRH = z;
            if (w.SPL_WRT == 0) s.SPL = z;
            if (w.SPH_WRT == 0) s.SPH = z;
            bool kernel = Bit(o.MSWL, Hw.MSWL_CPU_MODE) == 0;
            if (w.SPL_WRT == 0 && kernel) s.SSPL = z;   // G = OR(CPU_MODE, SPL_WRT)
            if (w.SPH_WRT == 0 && kernel) s.SSPH = z;
            if (w.MASK_FLAGS_WRT == 0) s.INT_MASKS = z;

            if (w.MARL_WRT == 0) s.MARL = w.MAR_IN_SRC != 0 ? o.PCL : z;
            if (w.MARH_WRT == 0) s.MARH = w.MAR_IN_SRC != 0 ? o.PCH : z;
            byte mdrIn = w.MDR_IN_SRC != 0 ? n.DATA_BUS : z;
            if (w.MDRL_WRT == 0) s.MDRL = mdrIn;
            if (w.MDRH_WRT == 0) s.MDRH = mdrIn;
        }

        // =====================================================================
        // Memory/BIOS Board (folha 4)
        //  Tabela de paginas (8K x 16): indice = MAR_H[7:3] | (PTB << 5) se FORCE_USER_PTB OR CPU_MODE
        //  Entrada: L = A11..A18, H bits 0..2 = A19..A21, 3 = MEMORY_IO, 4 = PRESENT, 5 = WRITEABLE
        //  MEMORY_IO = 1: 0000-7FFF BIOS, 8000-FF7F LOW_MEM, FF80-FFFF I/O (A4..A6)
        //  MEMORY_IO = 0: 8x AS6C4008, chip = A19..A21
        // =====================================================================
        void MemoryEval()
        {
            Microword w = s.W;
            n.BUS_TRISTATE = (byte)(Bit(s.MSWL, Hw.MSWL_DMA_ACK) | Bit(s.MSWL, Hw.MSWL_HALT));

            int ptSrc = w.FORCE_USER_PTB | Bit(s.MSWL, Hw.MSWL_CPU_MODE);
            n.PT_INDEX = (ushort)(((s.MARH >> 3) & 0x1F) | (ptSrc != 0 ? (s.PTB << 5) : 0));
            if (w.MDR_TO_PAGTBL_EN != 0) n.PT_DATA = (ushort)(s.MDRL | (s.MDRH << 8));
            else n.PT_DATA = (ushort)(pt_l[n.PT_INDEX] | (pt_h[n.PT_INDEX] << 8));

            uint addr;
            if (Bit(s.MSWL, Hw.MSWL_PAGING_EN) != 0)
            {
                int h = n.PT_DATA >> 8;
                addr = (uint)(s.MARL | ((s.MARH & 7) << 8));
                addr |= (uint)((n.PT_DATA & 0x7FF) << 11);
                n.MEMORY_IO = Bit(h, 3);
                n.PAGE_PRESENT = Bit(h, 4);
                n.PAGE_WRITEABLE = Bit(h, 5);
            }
            else
            {
                addr = s.MAR;
                n.MEMORY_IO = 1; n.PAGE_PRESENT = 1; n.PAGE_WRITEABLE = 1;
            }

            if (n.BUS_TRISTATE != 0)
            {
                n.ADDRESS = panel.Address & 0x3FFFFF;
                n.BUS_RD = panel.Rd; n.BUS_WR = panel.Wr; n.BUS_MEM_IO = panel.MemIo;
            }
            else
            {
                n.ADDRESS = addr & 0x3FFFFF;
                n.BUS_RD = w.RD; n.BUS_WR = w.WR; n.BUS_MEM_IO = n.MEMORY_IO;
            }

            int a16 = (int)(n.ADDRESS & 0xFFFF);
            n.IO_SEL = (n.BUS_MEM_IO != 0 && (a16 & 0xFF80) == 0xFF80) ? ((a16 >> 4) & 7) : -1;

            int drivers = 0;
            int v = 0xFF;
            if (n.BUS_RD != 0) { v &= MemoryRead(n.ADDRESS, n.IO_SEL, n.BUS_MEM_IO != 0); drivers++; }
            if (w.MDR_OUT_EN != 0) { v &= w.MDR_OUT_SRC != 0 ? s.MDRH : s.MDRL; drivers++; }
            if (n.BUS_TRISTATE != 0 && panel.Wr != 0) { v &= panel.Data; drivers++; }
            n.DATA_DRIVEN = drivers > 0;
            n.DATA_BUS = drivers > 0 ? (byte)v : (byte)0x00;          // pull-down 1K
        }

        byte MemoryRead(uint addr, int ioSel, bool memIo)
        {
            if (memIo)
            {
                if (ioSel >= 0) return dev.Read(ioSel, addr, false);
                int a = (int)(addr & 0xFFFF);
                if ((a & 0x8000) != 0) return lowmem[a & 0x7FFF];
                return bios[a & 0x7FFF];
            }
            uint chip = (addr >> 19) & 7;
            return highmem[chip * Hw.HIGHMEM_CHIP + (addr & 0x7FFFF)];
        }

        void MemoryFall()
        {
            Microword w = s.W;
            if (n.BUS_WR != 0)
            {
                if (n.BUS_RD != 0) Warn("RD e WR ativos juntos em {0:X6}", n.ADDRESS);
                byte d = n.DATA_BUS;
                if (!n.DATA_DRIVEN) Warn("escrita em {0:X6} com DATA_BUS sem driver (pull-down = 00)", n.ADDRESS);
                if (n.BUS_MEM_IO != 0)
                {
                    int a = (int)(n.ADDRESS & 0xFFFF);
                    if (n.IO_SEL < 0 && (a & 0x8000) != 0) lowmem[a & 0x7FFF] = d;   // BIOS: escrita ignorada
                }
                else
                {
                    uint chip = (n.ADDRESS >> 19) & 7;
                    highmem[chip * Hw.HIGHMEM_CHIP + (n.ADDRESS & 0x7FFFF)] = d;
                }
            }
            if (w.PAGTBL_RAM_WE != 0)
            {
                if (w.MDR_TO_PAGTBL_EN == 0) Warn("PAGTBL_RAM_WE sem MDR_TO_PAGTBL_EN: DQ sem driver em {0:X4}", n.PT_INDEX);
                pt_l[n.PT_INDEX] = (byte)(n.PT_DATA & 0xFF);
                pt_h[n.PT_INDEX] = (byte)(n.PT_DATA >> 8);
            }
        }

        // =====================================================================
        // Interrupts / Clk Board (folha 5)
        //  INT_REQ_n -> 74LS74 por borda; CLR por CLEAR_ALL_INTS ou ACK (74LS138)
        //  INT_STATUS_REG -> NAND com mascaras -> 74LS148 (IRQ0 = maior prioridade) -> INT_CODE_REG
        //  INT_PENDING = INT_REQUEST AND MSWL_INTERRUPT_ENABLE; ANY_INTERRUPTION = INT_PENDING OR DMA_REQ
        // =====================================================================
        static byte ClearMask(Microword w, byte intCode)
        {
            if (w.CLEAR_ALL_INTS != 0) return 0xFF;
            if (w.INT_ACK != 0) return (byte)(1 << ((intCode >> 1) & 7));
            return 0;
        }

        void IntClkIrqLines()
        {
            byte lines = dev.IrqLines();
            byte rising = (byte)(lines & ~lastIrqLines);
            lastIrqLines = lines;
            byte clr = ClearMask(s.W, s.INT_CODE);
            s.INT_FF = (byte)((s.INT_FF | rising) & ~clr);
        }

        void IntClkEval()
        {
            s.INT_FF &= (byte)~ClearMask(s.W, s.INT_CODE);
            int active = s.INT_STATUS & s.INT_MASKS;
            n.INT_REQUEST = (byte)(active != 0 ? 1 : 0);
            int code = 7;
            for (int j = 0; j < 8; j++) if ((active & (1 << j)) != 0) { code = j; break; }
            n.INT_ENCODER = (byte)((code & 7) << 1);
            n.INT_PENDING = (byte)(n.INT_REQUEST & Bit(s.MSWL, Hw.MSWL_INTERRUPT_ENABLE));
            n.ANY_INTERRUPTION = (byte)(n.INT_PENDING | panel.DmaReq);
        }

        void IntClkRise(State o)
        {
            s.INT_STATUS = o.INT_FF;
            if (o.W.INT_VECTOR_WRT == 0) s.INT_CODE = n.INT_ENCODER;
        }
    }
}
