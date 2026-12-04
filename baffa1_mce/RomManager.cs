using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace baffa1_mce
{
    public class RomManager
    {
        public const int NBR_ROMS = 15;
        public const int TOTAL_CONTROL_BITS = NBR_ROMS * 8;
        public const int CYCLES_PER_INSTR = 64;
        public const int NBR_INSTRUCTIONS = 256;
        public const int TOTAL_CYCLES = CYCLES_PER_INSTR * NBR_INSTRUCTIONS;

        public const int STRING_LEN = 256;
        public const int DESC_SIZE = NBR_INSTRUCTIONS * CYCLES_PER_INSTR * 256 + NBR_INSTRUCTIONS * 256;
        static readonly Encoding Latin1 = Encoding.GetEncoding(28591);
        public const int INFO_LEN = 256;

        public byte[][] ROMS = new byte[NBR_ROMS][];
        public string[] instr_names = new string[NBR_INSTRUCTIONS];
        public string[] info = new string[NBR_INSTRUCTIONS * CYCLES_PER_INSTR];

        public String current_filename = "";
        public String working_folder = "";

        public void Clear()
        {
            for (int i = 0; i < NBR_ROMS; i++)
            {
                ROMS[i] = new byte[NBR_INSTRUCTIONS * CYCLES_PER_INSTR];
            }
        }
        public void New()
        {
            for (int i = 0; i < NBR_INSTRUCTIONS * CYCLES_PER_INSTR; i++)
            {
                ResetLists(i);
            }

            for (int i = 0; i < RomManager.NBR_INSTRUCTIONS; i++)
            {
                instr_names[i] = "";
            }
        }



        public void ResetLists(int cycle)
        {
            info[cycle] = "";
            ROMS[0][cycle] = 0;
            ROMS[1][cycle] = 0;
            ROMS[2][cycle] = 0xC0;
            ROMS[3][cycle] = 0;
            ROMS[4][cycle] = 0;
            ROMS[5][cycle] = 0;
            ROMS[6][cycle] = 0;
            ROMS[7][cycle] = 0xF0;
            ROMS[8][cycle] = 0x8F;
            ROMS[9][cycle] = 0xFF;
            ROMS[10][cycle] = 0x7F;     // *_WRT inativos; U_ESCAPE_1 (bit 7) = 0
            ROMS[11][cycle] = 0x47;
            ROMS[12][cycle] = 0xC0;
            ROMS[13][cycle] = 0;
            ROMS[14][cycle] = 0;

        }

        public bool UsedCycle(int instr_nbr, int index)
        {
            return info[(instr_nbr * CYCLES_PER_INSTR) + index].Trim() != "";
        }




        /// <summary>Nome base do conjunto: "rom" (descricoes) + rom0..rom14. Aceita tambem que se abra um dos romN.</summary>
        public static string BaseName(string filename)
        {
            string dir = Path.GetDirectoryName(filename);
            string name = Path.GetFileName(filename);
            Match m = Regex.Match(name, @"^(.*rom)(\d{1,2})$", RegexOptions.IgnoreCase);
            if (m.Success && File.Exists(Path.Combine(dir ?? "", m.Groups[1].Value + "0"))) name = m.Groups[1].Value;
            return string.IsNullOrEmpty(dir) ? name : Path.Combine(dir, name);
        }

        void SetFolder(string filename)
        {
            current_filename = filename;
            string dir = Path.GetDirectoryName(Path.GetFullPath(filename));
            working_folder = string.IsNullOrEmpty(dir) ? System.Environment.CurrentDirectory : dir;
        }

        public bool Read(string filename)
        {
            filename = BaseName(filename);
            for (int i = 0; i < NBR_ROMS; i++)
                if (!File.Exists(filename + i.ToString())) return false;

            SetFolder(filename);
            Clear();
            New();

            // Descricoes: 16384 x 256 bytes + 256 nomes x 256 bytes. Sem o arquivo, comeca vazio.
            if (File.Exists(filename))
            {
                byte[] desc = File.ReadAllBytes(filename);
                for (int j = 0; j < NBR_INSTRUCTIONS * CYCLES_PER_INSTR; j++)
                    info[j] = Utils.GetStringFromByteArray(desc, j * INFO_LEN, INFO_LEN);
                int names = NBR_INSTRUCTIONS * CYCLES_PER_INSTR * INFO_LEN;
                for (int j = 0; j < NBR_INSTRUCTIONS; j++)
                    instr_names[j] = Utils.GetStringFromByteArray(desc, names + j * STRING_LEN, STRING_LEN);
            }

            // ROMs: so os primeiros 16K de cada 27512 sao usados (A14/A15 em GND)
            for (int i = 0; i < NBR_ROMS; i++)
            {
                byte[] fileBytes = File.ReadAllBytes(filename + i.ToString());
                int n = Math.Min(fileBytes.Length, TOTAL_CYCLES);
                Array.Copy(fileBytes, ROMS[i], n);
                for (int j = n; j < TOTAL_CYCLES; j++) ROMS[i][j] = 0xFF;
            }
            return true;
        }

        static byte[] Fixed(string s, int len)
        {
            byte[] b = new byte[len];
            if (s == null) return b;
            byte[] t = Latin1.GetBytes(s);
            Array.Copy(t, b, Math.Min(t.Length, len - 1));     // sempre termina em 0
            return b;
        }

        public byte[] ExportRomDesc()
        {
            byte[] d = new byte[DESC_SIZE];
            for (int i = 0; i < NBR_INSTRUCTIONS * CYCLES_PER_INSTR; i++)
                Array.Copy(Fixed(info[i], STRING_LEN), 0, d, i * STRING_LEN, STRING_LEN);
            int names = NBR_INSTRUCTIONS * CYCLES_PER_INSTR * STRING_LEN;
            for (int i = 0; i < NBR_INSTRUCTIONS; i++)
                Array.Copy(Fixed(instr_names[i], STRING_LEN), 0, d, names + i * STRING_LEN, STRING_LEN);
            return d;
        }

        public byte[][] ExportRoms()
        {
            return ROMS;
        }


        public bool Write(string filename)
        {
            filename = BaseName(filename);
            SetFolder(filename);

            File.WriteAllBytes(filename, ExportRomDesc());
            for (int j = 0; j < NBR_ROMS; j++)
                File.WriteAllBytes(filename + j.ToString(), ROMS[j]);

            using (StreamWriter sw = new StreamWriter(Path.Combine(working_folder, "opcode_list.txt"), false))
            {
                foreach (InstructionItem i in InstructionList().OrderBy(p => p.OpCode.Length))
                    sw.WriteLine(i.InstructionCode());
            }
            return File.Exists(filename);
        }

        public List<InstructionItem> InstructionList()
        {
            List<InstructionItem> lst = new List<InstructionItem>();

            for (int i = 0; i < RomManager.NBR_INSTRUCTIONS; i++)
            {
                if (instr_names[i].IndexOf("|") == -1)
                {
                    String inst = instr_names[i].Trim();
                    string _opcode = i.ToString("X2");

                    if (i > 0 && inst.IndexOf('\\') > -1)
                    {
                        foreach (String t in getInstrVariations(inst))
                        {
                            lst.Add(new InstructionItem() { Text = t, OpCode = _opcode, Value = i.ToString("X2") + ": " + instr_names[i] });
                        }
                    }
                    else
                        lst.Add(new InstructionItem() { Text = inst, OpCode = _opcode, Value = i.ToString("X2") + ": " + instr_names[i] });


                }
                else
                {
                    String[] n = instr_names[i].Split('|');
                    for (int j = 0; j < n.Length; j++)
                    {
                        String inst = n[j].Trim();
                        string _opcode = (j == 0 ? "" : "FD") + i.ToString("X2");

                        if (i > 0 && n[j].IndexOf('\\') > -1)
                        {
                            foreach (String t in getInstrVariations(inst))
                            {
                                lst.Add(new InstructionItem() { Text = t, OpCode = _opcode, Value = i.ToString("X2") + ": " + instr_names[i] });
                            }
                        }
                        else
                            lst.Add(new InstructionItem() { Text = inst, OpCode = _opcode, Value = i.ToString("X2") + ": " + instr_names[i] });
                    }
                }
            }

            return lst;
        }




        public List<String> NamesList()
        {
            List<String> lst = new List<String>();

            for (int i = 0; i < RomManager.NBR_INSTRUCTIONS; i++)
            {
                lst.Add(i.ToString("X2") + ": " + instr_names[i]);
            }

            return lst;
        }

        private List<string> getInstrVariations(String inst)
        {

            List<string> varlst = new List<string>();

            if (inst.IndexOf('\\') > -1)
            {
                String[] tokens = inst.Split('\\');
                String inst_params = inst.IndexOf(' ') > -1 ? inst.Substring(inst.IndexOf(' ')) : "";
                foreach (String t in tokens)
                {
                    string i = "";
                    if (t.IndexOf(' ') > -1)
                        i = t.Substring(0, t.IndexOf(' '));
                    else
                        i = t;

                    varlst.Add(i + inst_params);
                }
            }
            else
            {
                varlst.Add(inst);
            }

            return varlst;
        }


        private string Create_tasm_instruction(int icode, int escape, string instr_name, bool tasm_byte = false)
        {
            String inst = instr_name;
            int len = escape > 0 ? 2 : 1;

            len += Regex.Matches(instr_name, "i8").Count;
            len += Regex.Matches(instr_name, "u8").Count;
            len += (Regex.Matches(instr_name, "i16").Count * 2);
            len += (Regex.Matches(instr_name, "u16").Count * 2);

            if (!tasm_byte)
            {
                inst = inst.Replace("i8", "@");
                inst = inst.Replace("u8", "@");
                inst = inst.Replace("i16", "@");
                inst = inst.Replace("u16", "@");
            }

            inst = inst.Replace(", ", ",");
            inst = inst.Replace(" + ", "+");
            inst = inst.Replace(" - ", "-");
            inst = inst.Replace(" * ", "*");
            inst = inst.Replace(" ^ ", "^");


            string _params = icode.ToString("X2");

            if (escape == 1) _params += "FD";

            _params += "\t\t" + len.ToString();
            _params += "\t\t NOP \t\t 1";

            string line = "";
            if (inst.IndexOf('\\') > -1)
            {
                foreach (String t in getInstrVariations(inst))
                {
                    line += t.ToUpper();
                    line += "\t\t\t";
                    line += _params + "\r\n";
                }


                line = line.Trim(new char[] { '\r', '\n' });
            }
            else
            {
                line = inst.ToUpper();
                line += "\t\t\t";
                line += _params;
            }

            return line;
        }
        public void GenerateTasmTable(string filename, bool tasm_byte = false)
        {
            StreamWriter sw = new StreamWriter(filename, false);

            sw.WriteLine("\"TASMSOL\"");
            sw.WriteLine(".ALTWILD");
            sw.WriteLine("");

            for (int i = 1; i < NBR_INSTRUCTIONS; i++)
            {
                if (i % 0x10 == 0) sw.WriteLine("");

                if (instr_names[i].IndexOf('|') > -1)
                {
                    String[] instrs = instr_names[i].Split('|');
                    for (int j = instrs.Length - 1; j >= 0; j--)
                        sw.WriteLine(Create_tasm_instruction(i, j, instrs[j].Trim(), tasm_byte));
                }
                else
                    sw.WriteLine(Create_tasm_instruction(i, 0, instr_names[i].Trim(), tasm_byte));
            }
            sw.Close();
        }


        public string CalculateAVgCyclesPerInstruction()
        {
            string msg = "";
            int count = 0;
            int valid_total = 0;
            int invalid_total = 0;

            double average;

            msg += "Cycles per Instructions\r\n";
            msg += "-------------------------\r\n";

            for (int i = 0; i < 256; i++)
            {
                int inst_count = instr_names[i].IndexOf("|") > -1 || instr_names[i].IndexOf("-") > -1 ? 2 : 1;
                int current_count = 0;

                if (i == 0)
                {
                    for (int j = 0; j < 0x10; j++)
                    {
                        if (UsedCycle(i, j))
                        {
                            count++;
                            current_count++;
                        }
                    }
                    msg += i.ToString("X2") + ": " + current_count.ToString() + "\t";
                    if (current_count > 0) valid_total++; else invalid_total++;

                    current_count = 0;
                    for (int j = 0x10; j < 0x20; j++)
                    {
                        if (UsedCycle(i, j))
                        {
                            count++;
                            current_count++;
                        }
                    }
                    msg += "" + i.ToString("X2") + ": " + current_count.ToString() + "\t";
                    if (current_count > 0) valid_total++; else invalid_total++;

                    current_count = 0;
                    for (int j = 0x20; j < 64; j++)
                    {
                        if (UsedCycle(i, j))
                        {
                            count++;
                            current_count++;
                        }
                    }
                    msg += "" + i.ToString("X2") + ": " + current_count.ToString() + "\r\n";
                    if (current_count > 0) valid_total++; else invalid_total++;
                }
                else
                {
                    if (inst_count == 1)
                    {
                        for (int j = 0; j < 64; j++)
                        {
                            if (UsedCycle(i, j))
                            {
                                count++;
                                current_count++;
                            }
                        }
                        msg += i.ToString("X2") + ": " + current_count.ToString() + "\r\n";
                        if (current_count > 0) valid_total++; else invalid_total++;
                    }
                    else
                    {
                        for (int j = 0; j < 0x10; j++)
                        {
                            if (UsedCycle(i, j))
                            {
                                count++;
                                current_count++;
                            }
                        }
                        msg += i.ToString("X2") + ": " + current_count.ToString() + "\t";
                        if (current_count > 0) valid_total++; else invalid_total++;

                        current_count = 0;
                        for (int j = 0x10; j < 64; j++)
                        {
                            if (UsedCycle(i, j))
                            {
                                count++;
                                current_count++;
                            }
                        }
                        msg += "FD" + i.ToString("X2") + ": " + current_count.ToString() + "\r\n";
                        if (current_count > 0) valid_total++; else invalid_total++;
                    }
                }
            }

            average = ((double)count + 2) / valid_total; // the +2 accounts for fetch

            msg += "-------------------------\r\n";
            msg += "Valid Instr.: " + valid_total + "\r\n";
            msg += "Invalid Instr.: " + invalid_total + "\r\n";
            msg += "Average Cycles p/ Instr.: " + average.ToString("N2") + "\r\n";

            return msg;
        }
    }
}
