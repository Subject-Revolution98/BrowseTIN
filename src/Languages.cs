using System;
using System.Globalization;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using System.Text;

namespace BrowseTIN
{
    internal static class L
    {
        public static readonly string[] Codes={"ru","en","uk","es","fr","it"};
        public static readonly string[] Names={"Русский","English","Українська","Español","Français","Italiano"};
        static int current;
        public static CultureInfo Culture=CultureInfo.GetCultureInfo("ru-RU");
        static readonly Dictionary<string,string[]> Table=new Dictionary<string,string[]>();
        static L()
        {
            using (var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("Languages.txt"))
            using (var reader=new StreamReader(file,Encoding.UTF8))
            {
                string line;
                while ((line=reader.ReadLine())!=null)
                {
                    if (line.Length==0 || line.StartsWith("#")) continue;
                    string[] row=line.Replace("\\s"," ").Replace("\\r\\n","\r\n").Split('\t');
                    if (row.Length!=Codes.Length) throw new InvalidDataException(line);
                    Table.Add(row[0],row);
                }
            }
        }
        public static bool Supported(string locale) { return Array.IndexOf(Codes,locale)>=0; }
        public static void Use(string locale)
        {
            current=Math.Max(0,Array.IndexOf(Codes,locale));
            Culture=CultureInfo.CreateSpecificCulture(Codes[current]);
        }
        public static string T(string key)
        {
            string[] row;
            return current!=0 && Table.TryGetValue(key,out row) ? row[current] : key;
        }
    }
}
