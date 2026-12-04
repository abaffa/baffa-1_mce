// Baffa-1 - terminal do host: teclado sem bloqueio e saida crua (ANSI) para a UART0
// Copyright (C) 2026 Augusto Baffa - GPL v2 or later
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace baffa_1_emul
{
    public static class HostConsole
    {
        static Stream stdout;

        public static bool IsInteractive
        {
            get
            {
                try { return !Console.IsInputRedirected; }
                catch { return false; }
            }
        }

        public static void Open()
        {
            stdout = Console.OpenStandardOutput();
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) EnableVirtualTerminal();
            try { Console.TreatControlCAsInput = true; } catch (IOException) { }
        }

        public static void Close()
        {
            try { Console.TreatControlCAsInput = false; } catch (IOException) { }
            if (stdout != null) stdout.Flush();
        }

        public static void Put(byte c)
        {
            if (stdout == null) stdout = Console.OpenStandardOutput();
            stdout.WriteByte(c);
            stdout.Flush();
        }

        /// <summary>Proxima tecla como bytes para a linha serial (setas viram sequencias ANSI); null se nao ha tecla.</summary>
        public static byte[] PollKey()
        {
            try
            {
                if (!Console.KeyAvailable) return null;
            }
            catch (InvalidOperationException) { return null; }
            ConsoleKeyInfo k = Console.ReadKey(true);
            switch (k.Key)
            {
                case ConsoleKey.UpArrow: return new byte[] { 27, (byte)'[', (byte)'A' };
                case ConsoleKey.DownArrow: return new byte[] { 27, (byte)'[', (byte)'B' };
                case ConsoleKey.RightArrow: return new byte[] { 27, (byte)'[', (byte)'C' };
                case ConsoleKey.LeftArrow: return new byte[] { 27, (byte)'[', (byte)'D' };
                case ConsoleKey.Enter: return new byte[] { 13 };
                case ConsoleKey.Backspace: return new byte[] { 8 };
                case ConsoleKey.Escape: return new byte[] { 27 };
            }
            char ch = k.KeyChar;
            if ((k.Modifiers & ConsoleModifiers.Control) != 0)
            {
                if (k.Key == ConsoleKey.Oem6 || ch == (char)0x1D) return new byte[] { 0x1D };   // Ctrl-]
                if (k.Key >= ConsoleKey.A && k.Key <= ConsoleKey.Z) return new byte[] { (byte)(k.Key - ConsoleKey.A + 1) };
            }
            if (ch == '\n') ch = '\r';
            if (ch == 0 || ch > 255) return null;
            return new byte[] { (byte)ch };
        }

        // ------------------------------------------------------------ Windows 10+: sequencias ANSI
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr GetStdHandle(int nStdHandle);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

        static void EnableVirtualTerminal()
        {
            try
            {
                IntPtr h = GetStdHandle(-11);                  // STD_OUTPUT_HANDLE
                uint mode;
                if (GetConsoleMode(h, out mode)) SetConsoleMode(h, mode | 0x0004);   // ENABLE_VIRTUAL_TERMINAL_PROCESSING
            }
            catch (Exception) { }
        }
    }
}
