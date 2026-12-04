using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace baffa1_mce
{
    public static class Utils
    {

        public static int BoolToInt(bool b)
        {
            if (b == true) return 1;
            else return 0;
        }

        public static string FormatMemoName(string tmp_instr_name)
        {
            tmp_instr_name = tmp_instr_name.Trim();
            tmp_instr_name = tmp_instr_name.Replace(", ", ",");
            tmp_instr_name = tmp_instr_name.Replace(" + ", "+");
            tmp_instr_name = tmp_instr_name.Replace(" - ", "-");
            tmp_instr_name = tmp_instr_name.Replace(" * ", "*");
            tmp_instr_name = tmp_instr_name.Replace(" ^ ", "^");
            tmp_instr_name = tmp_instr_name.Replace(" / ", "/");

            tmp_instr_name = tmp_instr_name.Replace(" \\ ", "\\");
            tmp_instr_name = tmp_instr_name.Replace(" | ", "|");

            tmp_instr_name = tmp_instr_name.Replace("\t", " ");
            tmp_instr_name = tmp_instr_name.Replace("  ", " ");

            //tmp_instr_name = tmp_instr_name.Replace("/", "\\");
            //tmp_instr_name = tmp_instr_name.Replace("-", "|");

            tmp_instr_name = tmp_instr_name.Replace(",", ", ");
            tmp_instr_name = tmp_instr_name.Replace("+", " + ");
            tmp_instr_name = tmp_instr_name.Replace("-", " - ");
            tmp_instr_name = tmp_instr_name.Replace("*", " * ");
            tmp_instr_name = tmp_instr_name.Replace("/", " / ");
            tmp_instr_name = tmp_instr_name.Replace("^", " ^ ");
            tmp_instr_name = tmp_instr_name.Replace("|", " | ");
            return tmp_instr_name;
        }


        public static string StrBinToHex(string strBinary)
        {
            string strHex = Convert.ToInt32(strBinary, 2).ToString("X");
            return strHex;
        }

        public static int StrToInt(String s)
        {
            int ret = 0;
            s = (s ?? "").Trim();
            try
            {
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    ret = Convert.ToInt32(s.Substring(2), 16);
                else
                    ret = int.Parse(s);
            }
            catch { }
            return ret;
        }

        public static String IntToStrBin(int n)
        {
            String ret = "";
            if ((n & 0x80) != 0) ret += "1"; else ret += "0";
            if ((n & 0x40) != 0) ret += "1"; else ret += "0";
            if ((n & 0x20) != 0) ret += "1"; else ret += "0";
            if ((n & 0x10) != 0) ret += "1"; else ret += "0";
            if ((n & 0x08) != 0) ret += "1"; else ret += "0";
            if ((n & 0x04) != 0) ret += "1"; else ret += "0";
            if ((n & 0x02) != 0) ret += "1"; else ret += "0";
            if ((n & 0x01) != 0) ret += "1"; else ret += "0";

            return ret;
        }


        public static String GetStringFromByteArray(byte[] fileBytes2, int start, int max)
        {
            if (start >= fileBytes2.Length) return "";
            int len = 0;
            while (len < max && start + len < fileBytes2.Length && fileBytes2[start + len] != 0x00) len++;
            return Encoding.GetEncoding(28591).GetString(fileBytes2, start, len);
        }

    }
}
