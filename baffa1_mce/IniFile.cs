using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace baffa1_mce
{
    /// <summary>
    /// Arquivo .ini simples ([secao] / chave=valor), lido e gravado em C# puro.
    /// Substitui GetPrivateProfileString/WritePrivateProfileString (kernel32), que so existem no Windows,
    /// mantendo o mesmo formato de config.ini.
    /// </summary>
    public class IniFile
    {
        public string path;

        public IniFile(string Path)
        {
            path = Path;
        }

        List<string> ReadLines()
        {
            try
            {
                if (File.Exists(path)) return new List<string>(File.ReadAllLines(path, Encoding.Default));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new List<string>();
        }

        static bool IsSection(string line, out string name)
        {
            string t = line.Trim();
            name = null;
            if (t.StartsWith("[") && t.EndsWith("]")) { name = t.Substring(1, t.Length - 2).Trim(); return true; }
            return false;
        }

        public void IniWriteValue(string Section, string Key, string Value)
        {
            List<string> lines = ReadLines();
            bool inSection = false;
            int lastInSection = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                string sec;
                if (IsSection(lines[i], out sec))
                {
                    inSection = string.Equals(sec, Section, StringComparison.OrdinalIgnoreCase);
                    if (inSection) lastInSection = i;
                    continue;
                }
                if (!inSection) continue;
                if (lines[i].Trim() != "") lastInSection = i;
                int eq = lines[i].IndexOf('=');
                if (eq > 0 && string.Equals(lines[i].Substring(0, eq).Trim(), Key, StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = Key + "=" + Value;
                    Save(lines);
                    return;
                }
            }
            if (lastInSection < 0)
            {
                if (lines.Count > 0 && lines[lines.Count - 1].Trim() != "") lines.Add("");
                lines.Add("[" + Section + "]");
                lines.Add(Key + "=" + Value);
            }
            else lines.Insert(lastInSection + 1, Key + "=" + Value);
            Save(lines);
        }

        void Save(List<string> lines)
        {
            try { File.WriteAllLines(path, lines.ToArray(), Encoding.Default); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public string IniReadValue(string Section, string Key)
        {
            string current = null;
            foreach (string line in ReadLines())
            {
                string sec;
                if (IsSection(line, out sec)) { current = sec; continue; }
                if (!string.Equals(current, Section, StringComparison.OrdinalIgnoreCase)) continue;
                string t = line.TrimStart();
                if (t.StartsWith(";") || t.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq > 0 && string.Equals(line.Substring(0, eq).Trim(), Key, StringComparison.OrdinalIgnoreCase))
                {
                    string v = line.Substring(eq + 1).Trim();
                    if (v.Length >= 2 && v.StartsWith("\"") && v.EndsWith("\"")) v = v.Substring(1, v.Length - 2);
                    return v;
                }
            }
            return "";
        }
    }
}
