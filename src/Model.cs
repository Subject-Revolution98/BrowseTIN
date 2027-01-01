using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace BrowseTIN
{
    public sealed class Link
    {
        public string Name { get; set; }
        public string Url { get; set; }
        public string[] Folders { get; set; }
        internal string FolderLabel { get { return String.Join(" / ",NormalizeFolders(Folders)); } }
        internal static string[] NormalizeFolders(IEnumerable<string> folders)
        {
            return (folders??Enumerable.Empty<string>()).Where(s=>!String.IsNullOrWhiteSpace(s))
                .Select(s=>new string(s.Trim().Where(c=>!Char.IsControl(c) &&
                    Char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(80).ToArray()))
                .Where(s=>s.Length>0).Take(12).ToArray();
        }
        public Link() { }
        public Link(string name, string url) { Name = name; Url = url; }
    }

    public sealed class Note
    {
        public string Body { get; set; }
        public bool Pinned { get; set; }
        public DateTime ModifiedUtc { get; set; }
        public override string ToString()
        {
            string title=(Body??"").TrimStart();
            if (title.Length==0) return "…";
            int end=title.IndexOfAny(new[]{'\r','\n'});
            return title.Substring(0,Math.Min(70,end<0 ? title.Length : end));
        }
    }

    public sealed class Preferences
    {
        public string Locale { get; set; }
        public string Nick { get; set; }
        public string Repo { get; set; }
        public string AccentColor { get; set; }
        public string SurfaceColor { get; set; }
        public bool Welcomed { get; set; }
        public bool RestoreSession { get; set; }
        public List<Link> SessionTabs { get; set; }
        // Deliberately ignore the 0.3.0 "Preload" flag, which was enabled by default.
        public bool PrepareNextPage { get; set; }
        public bool ShowClock { get; set; }
        public bool Greet { get; set; }
        public bool ShowNotes { get; set; }
        public bool ShowFocus { get; set; }
        public int Wallpaper {get;set;}
        public Guid WallpaperId {get;set;}
        public bool LiveSky {get;set;}
        public int WidgetRows {get;set;}
        public List<string> WideCards {get;set;}
        public string DeskOne {get;set;}
        public string DeskTwo {get;set;}
        public string DeskThree {get;set;}
        public int WidgetColumns {get;set;}
        public int SeekInterval {get;set;}
        public bool LaunchMotion {get;set;}
        public bool DimWallpaper {get;set;}
        public bool CompactLinks {get;set;}
        public bool LockWidgets {get;set;}
        public bool Folded {get;set;}
        public bool ShowSeconds {get;set;}
        public bool ShowBrand {get;set;}
        public bool Use24Hour {get;set;}
        public bool QuietWidgets {get;set;}
        public bool OpenSearchTab {get;set;}
        public List<string> HomeWidgets { get; set; }
        public bool HidePlayer {get; set;}
        public List<string> DashboardWidgets { get; set; }
        public string DashboardTasks { get; set; }
        public string DashboardTarget { get; set; }
        public int FocusMinutes { get; set; }
        public int FocusRemainder { get; set; }
        public bool StrictTracking { get; set; }
        public bool HttpsOnly { get; set; }
        public bool BlockSensitivePermissions { get; set; }
        public string ProxyEndpoint { get; set; }
        public bool DarkSites { get; set; }
        public int DefaultZoom { get; set; }
        public int HistorySize { get; set; }
        public List<Note> Notes { get; set; }
        public string Engine { get; set; }
        public bool SaveMemory { get; set; }
        public bool LowMemoryActive { get; set; } // Explicit opt-in; never enabled during migration.
        public bool ShowLinks { get; set; }
        public bool ShowArtwork { get; set; }
        public bool KeepHistory { get; set; }
        public bool Animate { get; set; }
        public bool AllowMotionOverride { get; set; }
        public bool CustomImage { get; set; }
        public int SleepSeconds { get; set; }
        public List<Link> Shortcuts { get; set; }
        public List<Link> Bookmarks { get; set; }
        public List<Link> History { get; set; }

        public Preferences()
        {
            Engine = "Google";
            Locale="ru";
            Nick=Repo=ProxyEndpoint="";
            AccentColor="#72E4CE";
            SurfaceColor="#192E55";
            Greet=ShowClock=ShowNotes=ShowFocus=DarkSites=true;
            DefaultZoom=100;
            HistorySize=150;
            FocusMinutes=25;
            Notes=new List<Note>();
            SessionTabs=new List<Link>();
            LaunchMotion=ShowBrand=Use24Hour=true;
            Wallpaper=1;
            SeekInterval=10;
            WideCards=new List<string>();
            HomeWidgets=new List<string>{"calendar","todo","progress"};
            DashboardWidgets=new List<string> {"calendar","stopwatch","todo","calculator"};
            DashboardTasks=""; DashboardTarget="";
            SleepSeconds = 60;
            Animate = KeepHistory = SaveMemory = ShowArtwork = ShowLinks = true;
            Bookmarks = new List<Link>();
            History = new List<Link>();
            Shortcuts = new List<Link> {
                new Link("GitHub", "https://github.com/"),
                new Link("YouTube", "https://www.youtube.com/"),
                new Link("Telegram", "https://web.telegram.org/"),
                new Link("Reddit", "https://www.reddit.com/"),
                new Link("Wikipedia", "https://ru.wikipedia.org/")
            };
        }

        public void Visit(string name, string url)
        {
            if (!KeepHistory || !Address.IsWeb(url)) return;
            History.RemoveAll(x => x.Url == url);
            History.Insert(0, new Link(name, url));
            if (History.Count > HistorySize) History.RemoveRange(HistorySize, History.Count - HistorySize);
        }

        public bool Marked(string url) { return Bookmarks.Any(x => x.Url == url); }
        public void Toggle(string name, string url)
        {
            if (Address.IsWeb(url) && Bookmarks.RemoveAll(x => x.Url == url) == 0)
                Bookmarks.Insert(0, new Link(name, url));
        }

        static bool Invalid(Link l)
        {
            return l == null || String.IsNullOrWhiteSpace(l.Name) || !Address.IsWeb(l.Url);
        }

        public static Preferences Load(string file)
        {
            if (!File.Exists(file)) return new Preferences();
            byte[] raw=File.ReadAllBytes(file);
            string json=raw.Take(Marker.Length).SequenceEqual(Marker)
                ? Encoding.UTF8.GetString(ProtectedData.Unprotect(raw.Skip(Marker.Length).ToArray(),null,DataProtectionScope.CurrentUser))
                : Encoding.UTF8.GetString(raw).TrimStart('\uFEFF');
            var p = Serializer().Deserialize<Preferences>(json);
            if (p == null || p.Shortcuts == null || p.History == null || p.Bookmarks == null)
                throw new InvalidDataException(L.T("Нет списка ссылок."));
            if (!Address.Engines.ContainsKey(p.Engine ?? "")) p.Engine = "Google";
            if (p.SleepSeconds!=15 && p.SleepSeconds!=60 && p.SleepSeconds!=300) p.SleepSeconds=60;
            if (!L.Supported(p.Locale)) p.Locale="ru";
            if (p.HistorySize!=500 && p.HistorySize!=5000) p.HistorySize=150;
            if (p.DefaultZoom<50 || p.DefaultZoom>200) p.DefaultZoom=100;
            if (p.FocusMinutes<0 || p.FocusMinutes>180 || p.FocusRemainder<0 ||
                p.FocusRemainder>=60 || p.FocusMinutes*60+p.FocusRemainder<1 ||
                p.FocusMinutes*60+p.FocusRemainder>10800)
            { p.FocusMinutes=25; p.FocusRemainder=0; }
            if (p.Notes==null) p.Notes=new List<Note>();
            p.Notes.RemoveAll(n=>n==null || n.Body==null);
            p.Nick=p.Nick??"";
            p.HomeWidgets=(p.HomeWidgets??new List<string>()).Where(k=>WidgetCatalog.Keys.Contains(k)).Distinct().ToList();
            if(p.Wallpaper<0 || p.Wallpaper>3 || (p.Wallpaper==3 && p.WallpaperId==Guid.Empty))p.Wallpaper=0;
            p.WideCards=(p.WideCards??new List<string>()).Where(k=>WidgetCatalog.Keys.Contains(k)).Distinct().ToList();
            if(p.WidgetRows<0 || p.WidgetRows>3)p.WidgetRows=0;
            if(p.WidgetColumns<0 || p.WidgetColumns>4)p.WidgetColumns=0;
            if(p.SeekInterval!=5 && p.SeekInterval!=10 && p.SeekInterval!=15 && p.SeekInterval!=30)p.SeekInterval=10;
            p.DashboardWidgets=(p.DashboardWidgets??new List<string>()).Where(WidgetCatalog.IsExtra).Distinct().ToList();
            p.DashboardTasks=(p.DashboardTasks??"");
            if (p.DashboardTasks.Length>16000) p.DashboardTasks=p.DashboardTasks.Substring(0,16000);
            p.DashboardTarget=p.DashboardTarget??"";
            p.Repo=p.Repo??"";
            p.AccentColor=ThemeColors.Normalize(p.AccentColor,"#72E4CE");
            p.SurfaceColor=ThemeColors.Normalize(p.SurfaceColor,"#192E55");
            // Keep an invalid stored endpoint visible: never silently switch it to direct connections.
            p.ProxyEndpoint=p.ProxyEndpoint??"";
            p.Shortcuts = p.Shortcuts.Where(x => !Invalid(x)).Take(6).ToList();
            p.Bookmarks.RemoveAll(Invalid);
            p.Bookmarks=p.Bookmarks.Take(10000).ToList();
            foreach(var bookmark in p.Bookmarks) bookmark.Folders=Link.NormalizeFolders(bookmark.Folders);
            p.History.RemoveAll(Invalid);
            p.SessionTabs=p.RestoreSession?(p.SessionTabs??new List<Link>()).Where(l=>!Invalid(l)).Take(40).ToList():new List<Link>();
            return p;
        }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool MoveFileEx(string from, string to, int flags);

        static readonly byte[] Marker = Encoding.ASCII.GetBytes("BTIN3");
        internal static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength=64*1024*1024, RecursionLimit=64 };
        }

        // Links are replaced rather than edited. Notes are mutable while typing.
        internal Preferences Snapshot()
        {
            var copy=(Preferences)MemberwiseClone();
            copy.WideCards=WideCards.ToList();
            copy.HomeWidgets=HomeWidgets.ToList();
            copy.DashboardWidgets=DashboardWidgets.ToList();
            copy.Shortcuts=Shortcuts.ToList();
            copy.Bookmarks=Bookmarks.ToList();
            copy.History=History.ToList();
            copy.SessionTabs=SessionTabs.ToList();
            copy.Notes=Notes.Select(n=>new Note {Body=n.Body,Pinned=n.Pinned,ModifiedUtc=n.ModifiedUtc}).ToList();
            return copy;
        }

        public void Save(string file)
        {
            byte[] raw=Encoding.UTF8.GetBytes(Serializer().Serialize(this));
            byte[] blob=ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser);
            byte[] output=new byte[blob.Length+Marker.Length];
            Marker.CopyTo(output,0);
            blob.CopyTo(output,Marker.Length);
            WriteSafely(file,output);
        }

        internal static void WriteSafely(string file,byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp,bytes);
                // Same-volume rename. Do not delete the previous settings on a failed save.
                if (!MoveFileEx(temp, file, 1 | 8))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    public static class Address
    {
        public static readonly Dictionary<string,string> Engines = new Dictionary<string,string> {
            {"Google","https://www.google.com/search?q="},
            {"DuckDuckGo","https://duckduckgo.com/?q="},
            {"Brave","https://search.brave.com/search?q="},
            {"Startpage","https://www.startpage.com/sp/search?query="},
            {"Bing","https://www.bing.com/search?q="}
        };
        public static bool IsWeb(string value)
        {
            Uri u;
            return !String.IsNullOrWhiteSpace(value) && value.Length <= 8192 && !value.Any(Char.IsControl) &&
                Uri.TryCreate(value, UriKind.Absolute, out u) &&
                (u.Scheme == "https" || u.Scheme == "http") &&
                !String.IsNullOrEmpty(u.Host) && u.UserInfo.Length == 0;
        }

        // Null means an invalid or unsupported explicit URL, never a search for it.
        public static string Resolve(string text, string provider, bool allowSearch)
        {
            string q = (text ?? "").Trim();
            if (q.Length == 0 || q.Length > 4096 || q.Any(Char.IsControl)) return null;
            Uri u;
            if (q.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                q.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return IsWeb(q) ? new Uri(q).AbsoluteUri : null;

            if (q.IndexOf(' ') < 0 && Uri.TryCreate("https://" + q, UriKind.Absolute, out u)
                && IsWeb(u.AbsoluteUri))
            {
                bool local = u.IsLoopback || u.HostNameType == UriHostNameType.IPv4 ||
                    u.HostNameType == UriHostNameType.IPv6 || u.Host.EndsWith(".local");
                if (local || u.Host.Contains("."))
                {
                    if (local && Uri.TryCreate("http://" + q, UriKind.Absolute, out u))
                        return u.AbsoluteUri;
                    return u.AbsoluteUri;
                }
            }
            if (!allowSearch || q.Contains("://") || q.StartsWith(@"\\") ||
                Uri.TryCreate(q, UriKind.Absolute, out u)) return null;
            string prefix;
            if (!Engines.TryGetValue(provider, out prefix)) prefix = Engines["Google"];
            string result = prefix + Uri.EscapeDataString(q);
            return IsWeb(result) ? result : null;
        }
    }
}
