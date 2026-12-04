// Baffa-1 - emulador fiel ao esquematico (porte C# do baffa1emu)
// Micro-instrucao de 120 bits: mapa dos bits tirado da Controller Board (IC_RO01..IC_RO15).
// Valores crus como saem do registrador de pipeline (74273), sem inverter.
// Sinais *_WRT sao ativos em nivel baixo (vao direto ao G dos 74LS377).
// RD, WR, INT_ACK, CLEAR_ALL_INTS, MDR_OUT_EN e PAGTBL_RAM_WE sao ativos em alto.
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
using System;
using System.Text;

namespace baffa_1_emul
{
    public sealed class Microword
    {
        public const int ROMS = 15;
        public readonly byte[] Raw = new byte[ROMS];

        // ROM0 / ROM1
        public byte TYP, U_OFFSET, COND_INV, COND_FLAGS_SRC, COND_SEL, U_ESCAPE_0;
        // ROM2
        public byte U_ZF_IN_SRC, U_CF_IN_SRC, U_SF_IN_SRC, U_OF_IN_SRC, IR_WRT, STATUS_WRT;
        // ROM3 / ROM4
        public byte SHIFT_SRC, ZBUS_OUT_SRC, ALU_A_SRC, ALU_OP, ALU_MODE;
        // ROM5 / ROM6
        public byte ALU_CF_IN_SRC, ALU_CF_IN_INV, ZF_IN_SRC, ALU_CF_OUT_INV, CF_IN_SRC, SF_IN_SRC, OF_IN_SRC, RD, WR;
        // ROM7
        public byte ALU_B_SRC, DISPLAY_REG_LOAD, DL_WRT, DH_WRT, CL_WRT, CH_WRT;
        // ROM8
        public byte BL_WRT, BH_WRT, AL_WRT, AH_WRT, MDR_IN_SRC, MDR_OUT_SRC, MDR_OUT_EN, MDRL_WRT;
        // ROM9
        public byte MDRH_WRT, TDRL_WRT, TDRH_WRT, DIL_WRT, DIH_WRT, SIL_WRT, SIH_WRT, MARL_WRT;
        // ROM10
        public byte MARH_WRT, BPL_WRT, BPH_WRT, PCL_WRT, PCH_WRT, SPL_WRT, SPH_WRT, U_ESCAPE_1;
        // ROM11
        public byte U_ESC_IN_SRC, INT_VECTOR_WRT, MASK_FLAGS_WRT, MAR_IN_SRC, INT_ACK, CLEAR_ALL_INTS, PTB_WRT, PAGTBL_RAM_WE;
        // ROM12
        public byte MDR_TO_PAGTBL_EN, FORCE_USER_PTB, IC6_SPARE, GL_WRT, GH_WRT;
        // ROM13 / ROM14
        public byte IMM, IC2_SPARE;

        static byte B(byte v, int n) { return (byte)((v >> n) & 1); }

        public void CopyFrom(Microword o)
        {
            Buffer.BlockCopy(o.Raw, 0, Raw, 0, ROMS);
            Decode();
        }

        public void Decode()
        {
            byte[] r = Raw;
            // IC_RO01: TYP0 TYP1 U_OFFSET0..5
            TYP = (byte)(r[0] & 3);
            // IC_RO02: U_OFFSET6 COND_INV COND_FLAGS_SRC COND_SEL0..3 U_ESCAPE_0
            U_OFFSET = (byte)(((r[1] & 1) << 6) | ((r[0] >> 2) & 0x3F));
            COND_INV = B(r[1], 1);
            COND_FLAGS_SRC = B(r[1], 2);
            COND_SEL = (byte)((r[1] >> 3) & 0x0F);
            U_ESCAPE_0 = B(r[1], 7);
            // IC_RO03
            U_ZF_IN_SRC = (byte)(r[2] & 3);
            U_CF_IN_SRC = (byte)((r[2] >> 2) & 3);
            U_SF_IN_SRC = B(r[2], 4);
            U_OF_IN_SRC = B(r[2], 5);
            IR_WRT = B(r[2], 6);
            STATUS_WRT = B(r[2], 7);
            // IC_RO04
            SHIFT_SRC = (byte)(r[3] & 7);
            ZBUS_OUT_SRC = (byte)((r[3] >> 3) & 3);
            // IC_RO05
            ALU_A_SRC = (byte)(((r[3] >> 5) & 7) | ((r[4] & 7) << 3));
            ALU_OP = (byte)((r[4] >> 3) & 0x0F);
            ALU_MODE = B(r[4], 7);
            // IC_RO06
            ALU_CF_IN_SRC = (byte)(r[5] & 3);
            ALU_CF_IN_INV = B(r[5], 2);
            ZF_IN_SRC = (byte)((r[5] >> 3) & 3);
            ALU_CF_OUT_INV = B(r[5], 5);
            // IC_RO07
            CF_IN_SRC = (byte)(((r[5] >> 6) & 3) | ((r[6] & 1) << 2));
            SF_IN_SRC = (byte)((r[6] >> 1) & 3);
            OF_IN_SRC = (byte)((r[6] >> 3) & 7);
            RD = B(r[6], 6);
            WR = B(r[6], 7);
            // IC_RO08
            ALU_B_SRC = (byte)(r[7] & 7);
            DISPLAY_REG_LOAD = B(r[7], 3);
            DL_WRT = B(r[7], 4); DH_WRT = B(r[7], 5); CL_WRT = B(r[7], 6); CH_WRT = B(r[7], 7);
            // IC_RO09
            BL_WRT = B(r[8], 0); BH_WRT = B(r[8], 1); AL_WRT = B(r[8], 2); AH_WRT = B(r[8], 3);
            MDR_IN_SRC = B(r[8], 4); MDR_OUT_SRC = B(r[8], 5); MDR_OUT_EN = B(r[8], 6); MDRL_WRT = B(r[8], 7);
            // IC_RO10
            MDRH_WRT = B(r[9], 0); TDRL_WRT = B(r[9], 1); TDRH_WRT = B(r[9], 2); DIL_WRT = B(r[9], 3);
            DIH_WRT = B(r[9], 4); SIL_WRT = B(r[9], 5); SIH_WRT = B(r[9], 6); MARL_WRT = B(r[9], 7);
            // IC_RO11
            MARH_WRT = B(r[10], 0); BPL_WRT = B(r[10], 1); BPH_WRT = B(r[10], 2); PCL_WRT = B(r[10], 3);
            PCH_WRT = B(r[10], 4); SPL_WRT = B(r[10], 5); SPH_WRT = B(r[10], 6); U_ESCAPE_1 = B(r[10], 7);
            // IC_RO12
            U_ESC_IN_SRC = B(r[11], 0); INT_VECTOR_WRT = B(r[11], 1); MASK_FLAGS_WRT = B(r[11], 2);
            MAR_IN_SRC = B(r[11], 3); INT_ACK = B(r[11], 4); CLEAR_ALL_INTS = B(r[11], 5);
            PTB_WRT = B(r[11], 6); PAGTBL_RAM_WE = B(r[11], 7);
            // IC_RO13: MDR_TO_PAGTBL_EN FORCE_USER_PTB IC6_3..6 GL_WRT GH_WRT
            MDR_TO_PAGTBL_EN = B(r[12], 0); FORCE_USER_PTB = B(r[12], 1);
            IC6_SPARE = (byte)((r[12] >> 2) & 0x0F);
            GL_WRT = B(r[12], 6); GH_WRT = B(r[12], 7);
            // IC_RO14 / IC_RO15
            IMM = r[13];
            IC2_SPARE = r[14];
        }

        static readonly string[] TypName = { "offset", "branch", "pre-fetch", "post-fetch" };

        /// <summary>Texto curto com os sinais ativos (mesmo formato do baffa1emu).</summary>
        public string Describe()
        {
            int off = (U_OFFSET & 0x40) != 0 ? U_OFFSET - 128 : U_OFFSET;
            StringBuilder s = new StringBuilder();
            s.Append(TypName[TYP]).Append(off >= 0 ? "+" : "").Append(off);
            if (TYP == 1) s.AppendFormat(" cond={0}{1}{2}", COND_INV != 0 ? "!" : "", COND_SEL, COND_FLAGS_SRC != 0 ? "u" : "");
            s.AppendFormat(" A={0:D2} B={1} op={2:X}{3}", ALU_A_SRC, ALU_B_SRC, ALU_OP, ALU_MODE != 0 ? 'L' : 'A');
            if (ALU_B_SRC < 4) s.AppendFormat(" imm={0:X2}", IMM);
            if (RD != 0) s.Append(" RD");
            if (WR != 0) s.Append(" WR");
            if (MDR_OUT_EN != 0) s.Append(MDR_OUT_SRC != 0 ? " MDRH->D" : " MDRL->D");
            byte[] v = { IR_WRT, STATUS_WRT, AL_WRT, AH_WRT, BL_WRT, BH_WRT, CL_WRT, CH_WRT, DL_WRT, DH_WRT, GL_WRT, GH_WRT,
                         MDRL_WRT, MDRH_WRT, TDRL_WRT, TDRH_WRT, DIL_WRT, DIH_WRT, SIL_WRT, SIH_WRT,
                         MARL_WRT, MARH_WRT, BPL_WRT, BPH_WRT, PCL_WRT, PCH_WRT, SPL_WRT, SPH_WRT,
                         PTB_WRT, MASK_FLAGS_WRT, INT_VECTOR_WRT };
            string[] n = { "IR", "MSWL", "AL", "AH", "BL", "BH", "CL", "CH", "DL", "DH", "GL", "GH",
                           "MDRL", "MDRH", "TDRL", "TDRH", "DIL", "DIH", "SIL", "SIH",
                           "MARL", "MARH", "BPL", "BPH", "PCL", "PCH", "SPL", "SPH",
                           "PTB", "MASKS", "IVEC" };
            StringBuilder ws = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
                if (v[i] == 0) { if (ws.Length > 0) ws.Append(','); ws.Append(n[i]); }
            if (ws.Length > 0) s.Append(" W:").Append(ws);
            if (PAGTBL_RAM_WE != 0) s.Append(" PTWE");
            if (INT_ACK != 0) s.Append(" IACK");
            if (CLEAR_ALL_INTS != 0) s.Append(" ICLR");
            if ((IC2_SPARE & 1) != 0) s.Append(" NMIACK");
            return s.ToString();
        }
    }
}
