// Baffa-1 - descricao legivel de uma micro-instrucao (mesmo texto do tools/mkdesc.py)
// Usada pelo editor de microcodigo para preencher a descricao de cada passo a partir dos bits.
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
using System;
using System.Collections.Generic;

namespace baffa_1_emul
{
    public static class MicrowordText
    {
        static readonly string[] XName = {
            "al", "ah", "bl", "bh", "cl", "ch", "dl", "dh", "spl", "sph", "bpl", "bph", "sil", "sih", "dil", "dih",
            "pcl", "pch", "marl", "marh", "mdrl", "mdrh", "tdrl", "tdrh", "sspl", "ssph", "intcode", "masks", "intstatus",
            "w29", "w30", "w31", "mswh", "mswl", "gl", "gh" };
        static readonly string[] YName = { "imm", "imm", "imm", "imm", "mdrl", "mdrh", "tdrl", "tdrh" };
        static readonly string[] CondName = { "ZF", "CF", "SF", "OF", "LT", "LE", "BE", "DMA",
                                              "MODE", "WAIT", "INTPEND", "EXT", "DIR", "DISPREG", "CMP2.D6", "CMP2.D7" };
        static readonly string[] ZfName = { "keep", "alu", "and", "z0" };
        static readonly string[] CfName = { "keep", "alu", "a0", "z1", "a7", "zero", "zero", "zero" };
        static readonly string[] SfName = { "keep", "z7", "zero", "z2" };
        static readonly string[] OfName = { "keep", "alu", "z7", "z3", "x", "zero", "zero", "zero" };
        static readonly string[] UzName = { "keep", "alu", "and", "zero" };
        static readonly string[] UcName = { "keep", "alu", "a0", "a7" };
        static readonly string[] ShName = { "0", "ucf", "cf", "a0", "a7", "1", "1", "1" };
        // 74181, M=1 (logica) e M=0 (aritmetica sem carry); A = X, B = Y
        static readonly string[] Logic = { "~A", "~(A | B)", "~A & B", "0", "~(A & B)", "~B", "A ^ B", "A & ~B",
                                           "~A | B", "~(A ^ B)", "B", "A & B", "0xFF", "A | ~B", "A | B", "A" };
        static readonly string[] Arith = { "A", "A | B", "A | ~B", "-1", "A + (A & ~B)", "(A | B) + (A & ~B)", "A - B - 1", "(A & ~B) - 1",
                                           "A + (A & B)", "A + B", "(A | ~B) + (A & B)", "(A & B) - 1", "A + A", "(A | B) + A", "(A | ~B) + A", "A - 1" };

        // Operacoes usadas pelos geradores de microcodigo (uasm.py): (S, M, CF_IN_SRC, CF_IN_INV, CF_OUT_INV)
        static string Named(int s, int m, int src, int inv, int oinv)
        {
            if (m != 0)
            {
                switch (s)
                {
                    case 15: return "X"; case 10: return "Y"; case 11: return "X & Y"; case 14: return "X | Y";
                    case 6: return "X ^ Y"; case 9: return "~(X ^ Y)"; case 0: return "~X"; case 2: return "~X & Y"; case 3: return "0";
                }
                return null;
            }
            int k = s << 8 | src << 4 | inv << 2 | oinv;
            switch (k)
            {
                case 9 << 8 | 0 << 4 | 0 << 2 | 1: return "X + Y";
                case 9 << 8 | 1 << 4 | 1 << 2 | 1: return "X + Y + CF";
                case 9 << 8 | 2 << 4 | 1 << 2 | 1: return "X + Y + uCF";
                case 6 << 8 | 3 << 4 | 0 << 2 | 0: return "X - Y";
                case 6 << 8 | 1 << 4 | 0 << 2 | 0: return "X - Y - CF";
                case 6 << 8 | 2 << 4 | 0 << 2 | 0: return "X - Y - uCF";
                case 0 << 8 | 3 << 4 | 0 << 2 | 1: return "X + 1";
                case 0 << 8 | 2 << 4 | 1 << 2 | 1: return "X + uCF";
                case 15 << 8 | 0 << 4 | 0 << 2 | 0: return "X - 1";
                case 15 << 8 | 2 << 4 | 0 << 2 | 0: return "X - uCF";
            }
            return null;
        }

        /// <summary>Nome curto da operacao da ALU (S = ALU_OP, M = ALU_MODE), para o editor.</summary>
        public static string AluFunction(int s, int m) { return (m != 0 ? "L: " + Logic[s & 15] : "A: " + Arith[s & 15]); }

        static readonly KeyValuePair<string, int>[] Wrt = {
            W("dl", 7, 4), W("dh", 7, 5), W("cl", 7, 6), W("ch", 7, 7),
            W("bl", 8, 0), W("bh", 8, 1), W("al", 8, 2), W("ah", 8, 3), W("mdrl", 8, 7),
            W("mdrh", 9, 0), W("tdrl", 9, 1), W("tdrh", 9, 2), W("dil", 9, 3), W("dih", 9, 4),
            W("sil", 9, 5), W("sih", 9, 6), W("marl", 9, 7),
            W("marh", 10, 0), W("bpl", 10, 1), W("bph", 10, 2), W("pcl", 10, 3), W("pch", 10, 4),
            W("spl", 10, 5), W("sph", 10, 6),
            W("intvec", 11, 1), W("masks", 11, 2), W("ptb", 11, 6),
            W("gl", 12, 6), W("gh", 12, 7), W("ir", 2, 6), W("mswl", 2, 7) };
        static KeyValuePair<string, int> W(string n, int rom, int bit) { return new KeyValuePair<string, int>(n, rom * 8 + bit); }

        static int Bit(byte[] r, int rom, int b) { return (r[rom] >> b) & 1; }

        /// <summary>Linhas de descricao da micro-palavra r[0..14] no endereco addr.</summary>
        public static List<string> Describe(byte[] r, int addr)
        {
            List<string> L = new List<string>();
            List<string> wr = new List<string>();
            foreach (var w in Wrt) if (Bit(r, w.Value / 8, w.Value % 8) == 0) wr.Add(w.Key);
            bool marPc = Bit(r, 11, 3) != 0, mdrData = Bit(r, 8, 4) != 0;
            List<string> memDst = new List<string>(), pcDst = new List<string>(), zDst = new List<string>();
            bool ir = false;
            foreach (string n in wr)
            {
                if (mdrData && (n == "mdrl" || n == "mdrh")) memDst.Add(n);
                else if (marPc && (n == "marl" || n == "marh")) pcDst.Add(n);
                else if (n == "ir") ir = true;
                else zDst.Add(n);
            }

            int asrc = (r[3] >> 5) | ((r[4] & 7) << 3);
            int s = (r[4] >> 3) & 15, m = r[4] >> 7;
            int cfsrc = r[5] & 3, cfinv = (r[5] >> 2) & 1, coinv = (r[5] >> 5) & 1;
            string x = asrc < XName.Length ? XName[asrc] : "w" + asrc;
            int ysel = r[7] & 7;
            string y = ysel < 4 ? "0x" + r[13].ToString("X2") : YName[ysel];
            string e;
            string named = Named(s, m, cfsrc, cfinv, coinv);
            if (named != null) e = named.Replace("X", x).Replace("Y", y);
            else if (m != 0) e = Logic[s].Replace("A", x).Replace("B", y);
            else
            {
                e = Arith[s].Replace("A", x).Replace("B", y);
                string[] src = { "1", "CF", "uCF", "0" };          // pino CN (ativo baixo)
                string cn = src[cfsrc];
                if (cfinv != 0) cn = cn == "1" ? "0" : cn == "0" ? "1" : "~" + cn;
                if (cn == "0") e += " + 1";
                else if (cn == "CF" || cn == "uCF") e += " + ~" + cn;
                else if (cn.StartsWith("~")) e += " + " + cn.Substring(1);
                if (coinv != 0) e += " (cf inv)";
            }
            int sh = (r[3] >> 3) & 3;
            string shin = ShName[r[3] & 7];
            if (sh == 1) e = "(" + e + ") >> 1, in=" + shin;
            else if (sh == 2) e = "(" + e + ") << 1, in=" + shin;
            else if (sh == 3) e = "sext(" + e + ")";

            List<string> flags = new List<string>(), uflags = new List<string>();
            string zf = ZfName[(r[5] >> 3) & 3], cf = CfName[((r[5] >> 6) & 3) | ((r[6] & 1) << 2)];
            string sf = SfName[(r[6] >> 1) & 3], of = OfName[(r[6] >> 3) & 7];
            if (zf != "keep") flags.Add("ZF=" + zf);
            if (cf != "keep") flags.Add("CF=" + cf);
            if (sf != "keep") flags.Add("SF=" + sf);
            if (of != "keep") flags.Add("OF=" + of);
            string uz = UzName[r[2] & 3], uc = UcName[(r[2] >> 2) & 3];
            if (uz != "keep") uflags.Add("uZF=" + uz);
            if (uc != "keep") uflags.Add("uCF=" + uc);
            if (((r[2] >> 4) & 1) != 0) uflags.Add("uSF=z7");
            if (((r[2] >> 5) & 1) != 0) uflags.Add("uOF=alu");

            if (zDst.Count > 0) L.Add(string.Join(", ", zDst) + " <-- " + e);
            else if (flags.Count > 0 || uflags.Count > 0) L.Add("alu = " + e);
            if (flags.Count > 0) L.Add("flags: " + string.Join(" ", flags));
            if (uflags.Count > 0) L.Add("uflags: " + string.Join(" ", uflags));

            if (Bit(r, 6, 6) != 0) L.Add("read [mar]");
            if (memDst.Count > 0) L.Add(string.Join(", ", memDst) + " <-- data");
            if (ir) L.Add("ir <-- data");
            if (Bit(r, 6, 7) != 0) L.Add("write [mar] <-- " + (Bit(r, 8, 5) != 0 ? "mdrh" : "mdrl"));
            if (pcDst.Count > 0) L.Add(string.Join(", ", pcDst) + " <-- pc");
            if (Bit(r, 12, 1) != 0) L.Add("force user ptb");
            if (Bit(r, 11, 7) != 0) L.Add("page table write");
            if (Bit(r, 11, 4) != 0) L.Add("int ack");
            if (Bit(r, 11, 5) != 0) L.Add("clear all ints");
            if (Bit(r, 14, 0) != 0) L.Add("nmi ack");

            int typ = r[0] & 3;
            int o7 = (r[0] >> 2) | ((r[1] & 1) << 6);
            int off = (o7 & 64) != 0 ? o7 - 128 : o7;
            int inv = (r[1] >> 1) & 1, usrc = (r[1] >> 2) & 1, cond = (r[1] >> 3) & 15;
            int esc0 = r[1] >> 7, esc1 = r[10] >> 7;
            if (typ == 0) { if (off != 1) L.Add("goto " + ((addr + off) & 0x3FFF).ToString("X4")); }
            else if (typ == 1)
            {
                string c = CondName[cond];
                if (usrc != 0 && cond < 4) c = "u" + c;
                L.Add("if (" + (inv != 0 ? "!" : "") + c + ") goto " + ((addr + off) & 0x3FFF).ToString("X4") + " else +1");
            }
            else if (typ == 2) L.Add("fetch");
            else L.Add("next by IR" + (esc0 == 1 && esc1 == 0 ? "" : " (esc0=" + esc0 + " esc1=" + esc1 + ")"));
            return L;
        }
    }
}
