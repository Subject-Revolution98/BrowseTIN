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
        static readonly Regex HtmlTokens=new Regex(
            @"(?<folder><h3\b[^>]*>(?<name>.*?)</h3\s*>)|(?<open><dl\b[^>]*>)|(?<close></dl\s*>)|(?<link><a\b(?<attrs>[^>]*)>(?<title>.*?)</a\s*>)",
            RegexOptions.Singleline|RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2));
        static readonly Regex Href=new Regex(@"\bhref\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
        static readonly Regex Tags=new Regex("<[^>]*>",RegexOptions.None,TimeSpan.FromSeconds(1));

        void Add(string url,string title,IEnumerable<string> folders=null)
        {
            if (Links.Count>=Limit || !Address.IsWeb(url)) return;
            var uri=new Uri(url);
            if (!known.Add(uri.AbsoluteUri)) return;
            string name=new string((title??"").Trim().Take(140).Where(c=>!Char.IsControl(c) &&
                Char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).ToArray());
            Links.Add(new Link(name.Length==0?uri.Host:name,uri.AbsoluteUri){Folders=Link.NormalizeFolders(folders)});
        }
        static string Value(Dictionary<string,object> node,string key)
        {
            object item;
            return node.TryGetValue(key,out item) ? item as string : null;
        }
        void ReadTree(object value,IEnumerable<string> folders=null)
        {
            if (Links.Count==Limit) return;
            var dict=value as Dictionary<string,object>;
            var array=value as object[];
            if (array!=null)
            {
                foreach (object item in array) ReadTree(item,folders);
            }
            else if (dict!=null)
            {
                string title=Value(dict,"name")??Value(dict,"title")??Value(dict,"Name");
                string url=Value(dict,"url")??Value(dict,"uri")??Value(dict,"Url");
                Add(url,title,folders);
                object children;
                if(dict.TryGetValue("children",out children) && children is object[])
                {
                    var chain=Link.NormalizeFolders((folders??Enumerable.Empty<string>()).Concat(new[]{title}));
                    ReadTree(children,chain);
                }
                else
                    foreach (var child in dict.Values) ReadTree(child,folders);
            }
        }
        void ReadHtml(string content)
        {
            var folders=new List<string>();
            string pending=null;
            foreach(var token in HtmlTokens.Matches(content).Cast<Match>())
            {
                if(Links.Count>=Limit) break;
                if(token.Groups["folder"].Success)
                    pending=WebUtility.HtmlDecode(Tags.Replace(token.Groups["name"].Value,""));
                else if(token.Groups["open"].Success)
                {
                    if(folders.Count>=128) throw new InvalidDataException("Too many bookmark levels.");
                    folders.Add(pending); pending=null;
                }
                else if(token.Groups["close"].Success)
                {
                    if(folders.Count>0) folders.RemoveAt(folders.Count-1);
                    pending=null;
                }
                else
                {
                    var href=Href.Match(token.Groups["attrs"].Value);
                    if(!href.Success) continue;
                    string url=href.Groups[1].Success?href.Groups[1].Value:
                        href.Groups[2].Success?href.Groups[2].Value:href.Groups[3].Value;
                    Add(WebUtility.HtmlDecode(url),WebUtility.HtmlDecode(Tags.Replace(token.Groups["title"].Value,"")),folders);
                    pending=null;
                }
            }
        }

        sealed class BookmarkNode
        {
            internal readonly List<Link> Links=new List<Link>();
            internal readonly SortedDictionary<string,BookmarkNode> Children=new SortedDictionary<string,BookmarkNode>(StringComparer.CurrentCultureIgnoreCase);
            internal void Write(StringBuilder output,int depth)
            {
                string indent=new string(' ',depth*4);
                foreach(var link in Links)
                    output.Append(indent).Append("<DT><A HREF=\"").Append(WebUtility.HtmlEncode(link.Url)).Append("\">")
                        .Append(WebUtility.HtmlEncode(link.Name)).Append("</A>\r\n");
                foreach(var entry in Children)
                {
                    output.Append(indent).Append("<DT><H3>").Append(WebUtility.HtmlEncode(entry.Key)).Append("</H3>\r\n")
                        .Append(indent).Append("<DL><p>\r\n");
                    entry.Value.Write(output,depth+1);
                    output.Append(indent).Append("</DL><p>\r\n");
                }
            }
        }
        internal static string ExportBookmarks(IEnumerable<Link> bookmarks)
        {
            var root=new BookmarkNode();
            foreach(var link in bookmarks.Where(x=>x!=null && Address.IsWeb(x.Url)).Take(Limit))
            {
                var node=root;
                foreach(string folder in Link.NormalizeFolders(link.Folders))
                {
                    BookmarkNode child;
                    if(!node.Children.TryGetValue(folder,out child))
                        node.Children.Add(folder,child=new BookmarkNode());
                    node=child;
                }
                node.Links.Add(link);
            }
            var output=new StringBuilder("<!DOCTYPE NETSCAPE-Bookmark-file-1>\r\n<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\r\n<TITLE>BrowseTIN Bookmarks</TITLE>\r\n<H1>BrowseTIN Bookmarks</H1>\r\n<DL><p>\r\n");
            root.Write(output,1);
            return output.Append("</DL><p>\r\n").ToString();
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
                    data.ReadHtml(content);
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

    // A profile is read only after the user selects its folder and categories.
    // Known filenames are used; no directory scan, password/cookie files or source writes.
    internal sealed class ProfileImportBatch
    {
        public readonly List<Link> Bookmarks=new List<Link>(), History=new List<Link>();
        public readonly List<string> Warnings=new List<string>();
        public ImportOptions Options;
        public static ProfileImportBatch Read(string folder,bool firefox,bool bookmarks,bool history,bool settings)
        {
            var batch=new ProfileImportBatch();
            string bookmarksFile=Path.Combine(folder,firefox?"places.sqlite":"Bookmarks");
            string historyFile=Path.Combine(folder,firefox?"places.sqlite":"History");
            string optionsFile=Path.Combine(folder,firefox?"prefs.js":"Preferences");
            if(bookmarks) batch.ReadLinks(bookmarksFile,false,batch.Bookmarks);
            if(history) batch.ReadLinks(historyFile,true,batch.History);
            if(settings)
            {
                if(!File.Exists(optionsFile)) batch.Warnings.Add(Path.GetFileName(optionsFile)+": "+L.T("файл не найден"));
                else try { batch.Options=ImportOptions.Read(optionsFile); }
                catch(Exception ex) { batch.Warnings.Add(Path.GetFileName(optionsFile)+": "+ex.GetType().Name); }
            }
            return batch;
        }
        void ReadLinks(string path,bool history,List<Link> result)
        {
            if(!File.Exists(path)) { Warnings.Add(Path.GetFileName(path)+": "+L.T("файл не найден")); return; }
            try { result.AddRange(Transfer.Read(new[]{path},history).Links); }
            catch(Exception ex) { Warnings.Add(Path.GetFileName(path)+": "+ex.GetType().Name); }
        }
    }

    internal sealed partial class Browser
    {
        sealed partial class Studio
        {
            void Import()
            {
                Hint(L.T("Импорт из профиля: закройте исходный браузер, выберите папку профиля и нужные категории. Исходные данные не изменятся."),3);
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string[] names={"Google Chrome","Microsoft Edge","Brave","Mozilla Firefox","Waterfox"};
                string[] paths={Path.Combine(local,@"Google\Chrome\User Data"),Path.Combine(local,@"Microsoft\Edge\User Data"),Path.Combine(local,@"BraveSoftware\Brave-Browser\User Data"),Path.Combine(roaming,@"Mozilla\Firefox\Profiles"),Path.Combine(roaming,@"Waterfox\Profiles")};
                for(int i=0;i<names.Length;i++)
                {
                    int index=i;
                    Row(names[i]+"   →",delegate { ImportProfile(names[index],paths[index],index>=3); },i==0);
                }
                Hint(L.T("Или импортируйте отдельный файл: HTML, Bookmarks, JSON, CSV, TXT, History, places.sqlite. Пароли, cookie и сеансы не переносятся."),3);
                Row(L.T("Импорт закладок"),delegate { ReadImport(0); },true);
                Row(L.T("Экспорт закладок в HTML"),ExportBookmarks);
                Row(L.T("Импорт истории"),delegate { ReadImport(1); });
                Row(L.T("Добавить быстрые ссылки"),delegate { ReadImport(2); });
                Row(L.T("Открыть вкладки из файла"),delegate { ReadImport(3); });
                Row(L.T("Настройки из Preferences или prefs.js"),ReadOptions);
                Hint(L.T("До 10 000 ссылок за раз. Вкладки открываются только после подтверждения. Существующие закладки сохраняются."),3);
            }
            void ExportBookmarks()
            {
                using(var dialog=new SaveFileDialog {Filter="HTML bookmarks|*.html",FileName="BrowseTIN-bookmarks.html",DefaultExt="html",OverwritePrompt=true})
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                    try
                    {
                        Preferences.WriteSafely(dialog.FileName,Encoding.UTF8.GetBytes(Transfer.ExportBookmarks(p.Bookmarks)));
                        Alert(L.T("Закладки сохранены в HTML."));
                    }
                    catch(Exception) { Alert(L.T("Не удалось экспортировать закладки.")); }
                }
            }

            bool ChooseCategories(string browser,out bool bookmarks,out bool history,out bool settings)
            {
                bookmarks=history=settings=false;
                using(var dialog=new Form { Text=browser+"  ·  "+L.T("Импорт данных"),StartPosition=FormStartPosition.CenterParent,
                    ClientSize=new System.Drawing.Size(P(400),P(220)),BackColor=Art.Gray(25),ForeColor=System.Drawing.Color.White,
                    FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.None,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false })
                {
                    var categories=new CheckedListBox { CheckOnClick=true,BackColor=Art.Gray(25),ForeColor=System.Drawing.Color.White,BorderStyle=BorderStyle.None,Font=Font };
                    categories.Items.Add(L.T("Закладки"),true);
                    categories.Items.Add(L.T("История"),false);
                    categories.Items.Add(L.T("Настройки из Preferences или prefs.js"),false);
                    categories.SetBounds(P(15),P(15),P(370),P(130)); dialog.Controls.Add(categories);
                    var go=new Button { Text=L.T("Далее"),DialogResult=DialogResult.OK,ForeColor=System.Drawing.Color.Black };
                    go.SetBounds(P(200),P(165),P(180),P(40));dialog.Controls.Add(go);
                    var cancel=new Button { Text=L.T("Отмена"),DialogResult=DialogResult.Cancel,ForeColor=System.Drawing.Color.Black };
                    cancel.SetBounds(P(15),P(165),P(175),P(40));dialog.Controls.Add(cancel);
                    dialog.AcceptButton=go;dialog.CancelButton=cancel;
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return false;
                    bookmarks=categories.GetItemChecked(0);
                    history=categories.GetItemChecked(1);
                    settings=categories.GetItemChecked(2);
                    return bookmarks||history||settings;
                }
            }

            async void ImportProfile(string browser,string initial,bool firefox)
            {
                if (b.readOnly) { Alert(L.T("Не удалось прочитать настройки. Старый файл сохранён, изменения временные.")); return; }
                string folder;
                using(var picker=new FolderBrowserDialog { ShowNewFolderButton=false,Description=browser+"  ·  "+
                    L.T(firefox?"Выберите папку конкретного профиля, где находятся places.sqlite и prefs.js.":"Выберите Default, Profile 1 или папку конкретного профиля с файлами Bookmarks, History, Preferences.") })
                {
                    if(Directory.Exists(initial))
                    {
                        picker.SelectedPath=initial;
                        try {
                            if(!firefox && Directory.Exists(Path.Combine(initial,"Default"))) picker.SelectedPath=Path.Combine(initial,"Default");
                            else if(firefox) {
                                var profiles=Directory.GetDirectories(initial).Where(x=>File.Exists(Path.Combine(x,"places.sqlite")) || File.Exists(Path.Combine(x,"prefs.js"))).Take(2).ToArray();
                                if(profiles.Length==1) picker.SelectedPath=profiles[0];
                            }
                        } catch(Exception) { }
                    }
                    if(picker.ShowDialog(this)!=DialogResult.OK) return;
                    folder=picker.SelectedPath;
                }
                bool bookmarks,history,settings;
                if(!ChooseCategories(browser,out bookmarks,out history,out settings)) return;
                busy=true;
                try
                {
                    var data=await Task.Run(()=>ProfileImportBatch.Read(folder,firefox,bookmarks,history,settings));
                    var existing=new HashSet<string>(p.Bookmarks.Select(l=>l.Url),StringComparer.Ordinal);
                    var fresh=data.Bookmarks.Where(l=>existing.Add(l.Url)).Take(Math.Max(0,10000-p.Bookmarks.Count)).ToList();
                    existing=new HashSet<string>(p.History.Select(l=>l.Url),StringComparer.Ordinal);
                    var visits=data.History.Where(l=>existing.Add(l.Url)).Take(Math.Max(0,5000-p.History.Count)).ToList();
                    var opt=data.Options;
                    existing=new HashSet<string>(p.Bookmarks.Select(l=>l.Url).Concat(fresh.Select(l=>l.Url)),StringComparer.Ordinal);
                    var sites=opt==null?new List<string>():opt.Sites.Where(url=>existing.Add(url)).Take(Math.Max(0,Math.Min(100,10000-p.Bookmarks.Count-fresh.Count))).ToList();
                    var lines=new List<string> {browser, L.T("Закладки")+": "+fresh.Count+" / "+data.Bookmarks.Count,
                        L.T("История")+": "+visits.Count+" / "+data.History.Count};
                    lines.AddRange(fresh.Take(3).Select(l=>Short(l.Url)));
                    if(opt!=null)
                    {
                        if(opt.Locale!=null) lines.Add(L.T("Язык интерфейса")+": "+L.Names[Array.IndexOf(L.Codes,opt.Locale)]);
                        if(opt.Engine!=null) lines.Add(L.T("Поисковая система")+": "+opt.Engine);
                        if(sites.Count>0) lines.Add(L.T("Стартовые страницы в закладки")+": "+sites.Count);
                    }
                    if(data.Warnings.Count>0) lines.AddRange(data.Warnings);
                    if(fresh.Count==0 && visits.Count==0 && sites.Count==0 && (opt==null || (opt.Engine==null && opt.Locale==null)))
                    { Alert(String.Join(Environment.NewLine,lines)+Environment.NewLine+L.T("Нет новых ссылок или достигнут лимит.")); return; }
                    if(!Confirm(String.Join(Environment.NewLine,lines)+Environment.NewLine+L.T("Сохранить")+"?")) return;
                    p.Bookmarks.AddRange(fresh);
                    p.History.AddRange(visits);
                    foreach(var url in sites) p.Bookmarks.Add(new Link(new Uri(url).Host,url));
                    if(p.History.Count>p.HistorySize) p.HistorySize=p.History.Count<=500?500:5000;
                    if(opt!=null && opt.Locale!=null) p.Locale=opt.Locale;
                    if(opt!=null && opt.Engine!=null) p.Engine=opt.Engine;
                    b.Changed();
                    b.Flush();
                    Alert(b.dirty?L.T("Не удалось сохранить настройки на диске."):L.T("Готово"));
                    busy=false;
                    Close();
                }
                catch(Exception) { Alert(L.T("Не удалось прочитать файл. Проверьте формат и закройте исходный браузер.")); }
                finally { busy=false; }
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
                        int room=destination==1?5000-target.Count:destination==2?6-target.Count:destination==3?12:10000-target.Count;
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
