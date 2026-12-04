// Baffa-1 - emulador fiel ao esquematico (porte C# do baffa1emu)
// Modelos de CIs TTL.
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
namespace baffa_1_emul
{
    public static class Ttl
    {
        /// <summary>
        /// Dois 74181 em cascata, convencao de dados ativos em alto (como ligado no Baffa-1).
        /// Pino Cn: 1 = sem carry, 0 = carry. Pino Cn+4: 0 = carry de saida.
        /// P = A | (B &amp; S0) | (~B &amp; S1);  Q = (A &amp; ~B &amp; S2) | (A &amp; B &amp; S3)
        /// Modo logico (M=1): F = ~(P ^ Q).  Modo aritmetico (M=0): F = P + Q + carry.
        /// </summary>
        public static byte Alu181x8(byte a, byte b, byte s, byte m, byte cnPin, out byte cn4Pin)
        {
            int s0 = (s & 1) != 0 ? 0xFF : 0, s1 = (s & 2) != 0 ? 0xFF : 0;
            int s2 = (s & 4) != 0 ? 0xFF : 0, s3 = (s & 8) != 0 ? 0xFF : 0;
            int p = (a | (b & s0) | (~b & s1)) & 0xFF;
            int q = ((a & ~b & s2) | (a & b & s3)) & 0xFF;
            int sum = p + q + (cnPin != 0 ? 0 : 1);
            cn4Pin = (byte)((sum & 0x100) != 0 ? 0 : 1);   // em modo logico o pino reflete o carry interno
            if (m != 0) return (byte)(~(p ^ q) & 0xFF);
            return (byte)(sum & 0xFF);
        }
    }
}
