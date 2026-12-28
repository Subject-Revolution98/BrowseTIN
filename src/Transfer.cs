using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Net;

namespace BrowseTIN
{
    // Only read files explicitly chosen by the user. No profile discovery,
    // credentials, cookies, or code evaluation. A preview precedes any change.
    internal sealed class Transfer
    {
        public readonly List<Link> Links=new List<Link>();
        readonly HashSet<string> known=new HashSet<string>(StringComparer.Ordinal);
        const int Limit=10000;
        static readonly Regex Anchors=new Regex(@"<a\b[^>]*?\bhref\s*=\s*[""']([^""']+)[""'][^>]*>(.*?)</a\s*>",
            RegexOptions.Singleline|RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2));
        static readonly Regex Tags=new Regex("<[^>]*>",RegexOptions.None,TimeSpan.FromSeconds(1));

        void Add(string url,string title)
        {
            if (Links.Count>=Limit || !Address.IsWeb(url)) return;
            var uri=new Uri(url);
            if (!known.Add(uri.AbsoluteUri)) return;
            string name=new string((title??"").Trim().Take(140).Where(c=>!Char.IsControl(c) &&
                Char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).ToArray());
            Links.Add(new Link(name.Length==0?uri.Host:name,uri.AbsoluteUri));
        }
        static string Value(Dictionary<string,object> node,string key)
        {
            object item;
            return node.TryGetValue(key,out item) ? item as string : null;
        }
        void ReadTree(object value)
        {
            if (Links.Count==Limit) return;
            var dict=value as Dictionary<string,object>;
            var array=value as object[];
            if (array!=null)
            {
                foreach (object item in array) ReadTree(item);
            }
            else if (dict!=null)
            {
                Add(Value(dict,"url")??Value(dict,"uri")??Value(dict,"Url"),Value(dict,"name")??Value(dict,"title")??Value(dict,"Name"));
                foreach (var child in dict.Values) ReadTree(child);
            }
        }
        void ReadCsv(string text)
        {
            using (var parser=new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(text)))
            {
                parser.SetDelimiters(",");
                string[] header=parser.ReadFields();
                if (header==null) return;
                string[] fields=header.Select(x=>x.Trim().ToLowerInvariant()).ToArray();
                if (fields.Any(n=>n=="password" || n=="пароль" || n=="username")) throw new InvalidDataException();
                int url=Array.IndexOf(fields,"url"), title=Array.IndexOf(fields,"title");
                if (title<0) title=Array.IndexOf(fields,"name");
                if (url<0) return;
                while (!parser.EndOfData && Links.Count<Limit)
                {
                    string[] parts=parser.ReadFields();
                    if (parts!=null && parts.Length>url) Add(parts[url],title>=0 && parts.Length>title?parts[title]:null);
                }
            }
        }

        public static Transfer Read(string[] paths,bool history)
        {
            var data=new Transfer();
            foreach (string path in paths)
            {
                if (data.Links.Count==Limit) break;
                var info=new FileInfo(path);
                if (info.Name.Equals("History",StringComparison.OrdinalIgnoreCase) || info.Extension.Equals(".sqlite",StringComparison.OrdinalIgnoreCase))
                {
                    data.Database(path,history);
                    continue;
                }
                if (info.Length>16*1024*1024) throw new InvalidDataException();
                string content=File.ReadAllText(path).TrimStart();
                if (content.StartsWith("<"))
                {
                    foreach (Match m in Anchors.Matches(content))
                    {
                        data.Add(WebUtility.HtmlDecode(m.Groups[1].Value),WebUtility.HtmlDecode(Tags.Replace(m.Groups[2].Value,"")));
                        if (data.Links.Count==Limit) break;
                    }
                }
                else if (content.StartsWith("{") || content.StartsWith("["))
                    data.ReadTree(Preferences.Serializer().DeserializeObject(content));
                else if (info.Extension.Equals(".csv",StringComparison.OrdinalIgnoreCase)) data.ReadCsv(content);
                else using(var lines=new StringReader(content))
                {
                    string line;
                    while ((line=lines.ReadLine())!=null && data.Links.Count<Limit) data.Add(line.Trim(),null);
                }
            }
            return data;
        }

        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] name,out IntPtr db,int flags,IntPtr vfs);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] query,int len,out IntPtr stmt,IntPtr tail);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int i);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
        static byte[] Utf8(string s) { return Encoding.UTF8.GetBytes(s+"\0"); }
        void Database(string path,bool history)
        {
            bool firefox=path.EndsWith(".sqlite",StringComparison.OrdinalIgnoreCase);
            if (!firefox && !history) throw new InvalidDataException();
            string sql=!firefox ? "SELECT url,title FROM urls ORDER BY last_visit_time DESC LIMIT 10000" :
                history ? "SELECT url,title FROM moz_places WHERE last_visit_date IS NOT NULL ORDER BY last_visit_date DESC LIMIT 10000" :
                "SELECT p.url,b.title FROM moz_bookmarks b JOIN moz_places p ON b.fk=p.id WHERE b.type=1 ORDER BY b.dateAdded DESC LIMIT 10000";
            IntPtr db=IntPtr.Zero, stmt=IntPtr.Zero;
            try
            {
                if (sqlite3_open_v2(Utf8(path),out db,1,IntPtr.Zero)!=0 || // SQLITE_OPEN_READONLY
                    sqlite3_prepare_v2(db,Utf8(sql),-1,out stmt,IntPtr.Zero)!=0) throw new InvalidDataException();
                int result;
                while ((result=sqlite3_step(stmt))==100)
                {
                    Add(Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0)),Marshal.PtrToStringUni(sqlite3_column_text16(stmt,1)));
                    if (Links.Count==Limit) return;
                }
                if (result!=101) throw new InvalidDataException();
            }
            finally
            {
                if (stmt!=IntPtr.Zero) sqlite3_finalize(stmt);
                if (db!=IntPtr.Zero) sqlite3_close(db);
            }
        }
    }

    internal sealed partial class Browser
    {
        sealed partial class Studio
        {
            void Import()
            {
                Hint("Chrome, Edge, Brave, Firefox   ·   HTML, Bookmarks, JSON, CSV, TXT, History, places.sqlite",2);
                Hint(L.T("Закройте исходный браузер перед выбором базы. Для вкладок подойдёт TXT со ссылками по одной в строке. Пароли и cookie не переносятся."),3);
                Row(L.T("Импорт закладок"),delegate { ReadImport(0); },true);
                Row(L.T("Импорт истории"),delegate { ReadImport(1); });
                Row(L.T("Добавить быстрые ссылки"),delegate { ReadImport(2); });
                Row(L.T("Открыть вкладки из файла"),delegate { ReadImport(3); });
                Row(L.T("Настройки из Preferences или prefs.js"),ReadOptions);
                Hint(L.T("До 10 000 ссылок за раз. Вкладки открываются только после подтверждения. Существующие закладки сохраняются."),3);
            }
            async void ReadImport(int destination)
            {
                if (b.readOnly) { Alert(L.T("Не удалось прочитать настройки. Старый файл сохранён, изменения временные.")); return; }
                using(var file=new OpenFileDialog {Multiselect=true,Filter="HTML, JSON, CSV, TXT, SQLite|*.html;*.htm;*.json;*.csv;*.txt;*.sqlite;Bookmarks;History|*.*|*.*"})
                {
                    if(file.ShowDialog(this)!=DialogResult.OK) return;
                    string[] paths=file.FileNames;
                    busy=true;
                    try
                    {
                        Transfer batch=await Task.Run(()=>Transfer.Read(paths,destination==1));
                        var target=destination==0?p.Bookmarks:destination==1?p.History:destination==2?p.Shortcuts:new List<Link>();
                        var existing=new HashSet<string>(target.Select(l=>l.Url),StringComparer.Ordinal);
                        int room=destination==1?5000-target.Count:destination==2?6-target.Count:destination==3?12:10000;
                        var fresh=batch.Links.Where(l=>!existing.Contains(l.Url)).Take(Math.Max(0,room)).ToList();
                        if (fresh.Count==0) { Alert(L.T("Нет новых ссылок или достигнут лимит.")); return; }
                        if (!Confirm(String.Format(L.T("Найдено ссылок: {0}. Добавить {1}?"),batch.Links.Count,fresh.Count)+
                            Environment.NewLine+String.Join(Environment.NewLine,fresh.Take(4).Select(l=>Short(l.Url))))) return;
                        if (destination==3)
                        {
                            busy=false;
                            ExitTo(delegate { foreach(var link in fresh) b.NewTab(link.Url); });
                            return;
                        }
                        target.AddRange(fresh);
                        if (destination==1 && target.Count>p.HistorySize) p.HistorySize=target.Count<=500?500:5000;
                        b.Changed();
                        b.Flush();
                        Alert(b.dirty?L.T("Не удалось сохранить настройки на диске."):L.T("Готово"));
                    }
                    catch(Exception) { Alert(L.T("Не удалось прочитать файл. Проверьте формат и закройте исходный браузер.")); }
                    finally { busy=false; }
                }
            }
        }
    }
}
