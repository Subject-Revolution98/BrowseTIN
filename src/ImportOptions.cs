using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace BrowseTIN
{
    internal sealed class ImportOptions
    {
        public string Locale, Engine;
        public readonly List<string> Sites=new List<string>();
        void Site(string value)
        {
            if (!Address.IsWeb(value)) return;
            string url=new Uri(value).AbsoluteUri;
            if (!Sites.Contains(url)) Sites.Add(url);
        }
        void Language(string value)
        {
            if (Locale!=null || String.IsNullOrWhiteSpace(value)) return;
            string lang=value.Trim().Split('-',',','_')[0].ToLowerInvariant();
            if (L.Supported(lang)) Locale=lang;
        }
        void Search(string value)
        {
            Engine=Address.Engines.Keys.FirstOrDefault(s=>String.Equals(value,s,StringComparison.OrdinalIgnoreCase));
        }
        static object Node(object root,params string[] path)
        {
            foreach(var key in path)
            {
                var obj=root as Dictionary<string,object>;
                if (obj==null || !obj.TryGetValue(key,out root)) return null;
            }
            return root;
        }
        public static ImportOptions Read(string path)
        {
            if (new FileInfo(path).Length>16*1024*1024) throw new InvalidDataException();
            var result=new ImportOptions();
            var json=Preferences.Serializer();
            if (Path.GetFileName(path).Equals("prefs.js",StringComparison.OrdinalIgnoreCase))
            {
                // This is a text parser. Never evaluate a browser preferences script.
                var allowed=new Regex(@"^\s*user_pref\(""(intl.locale.requested|intl.accept_languages|browser.search.defaultenginename|browser.startup.homepage)"",\s*(""(?:\\.|[^""\\])*"")\s*\);\s*$",
                    RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(200));
                foreach(var line in File.ReadLines(path))
                {
                    var item=allowed.Match(line);
                    if (!item.Success) continue;
                    string value=json.Deserialize<string>(item.Groups[2].Value);
                    switch(item.Groups[1].Value)
                    {
                        case "browser.startup.homepage":
                            foreach(string url in value.Split('|')) result.Site(url);
                            break;
                        case "browser.search.defaultenginename": result.Search(value); break;
                        case "intl.locale.requested": result.Locale=null; result.Language(value); break;
                        default: result.Language(value); break;
                    }
                }
            }
            else
            {
                var data=json.DeserializeObject(File.ReadAllText(path));
                result.Language(Node(data,"intl","app_locale") as string);
                result.Language(Node(data,"intl","selected_languages") as string);
                result.Language(Node(data,"intl","accept_languages") as string);
                result.Search(Node(data,"default_search_provider_data","template_url_data","short_name") as string);
                if (result.Engine==null) result.Search(Node(data,"default_search_provider","name") as string);
                result.Site(Node(data,"homepage") as string);
                var urls=Node(data,"session","startup_urls") as object[];
                if (urls!=null) foreach(var url in urls) result.Site(url as string);
            }
            return result;
        }
    }

    internal sealed partial class Browser
    {
        sealed partial class Studio
        {
            async void ReadOptions()
            {
                if (b.readOnly) { Alert(L.T("Не удалось прочитать настройки. Старый файл сохранён, изменения временные.")); return; }
                using(var file=new OpenFileDialog { Filter="Chrome, Edge, Brave, Firefox|Preferences;prefs.js;*.json|*.*|*.*" })
                {
                    if (file.ShowDialog(this)!=DialogResult.OK) return;
                    string path=file.FileName;
                    busy=true;
                    try
                    {
                        var data=await Task.Run(()=>ImportOptions.Read(path));
                        var lines=new List<string>();
                        if (data.Locale!=null) lines.Add(L.T("Язык интерфейса")+"   ·   "+L.Names[Array.IndexOf(L.Codes,data.Locale)]);
                        if (data.Engine!=null) lines.Add(L.T("Поисковая система")+"   ·   "+data.Engine);
                        var sites=data.Sites.Where(url=>!p.Marked(url)).Take(100).ToList();
                        if (sites.Count>0)
                        {
                            lines.Add(L.T("Закладки")+"   ·   "+sites.Count);
                            lines.AddRange(sites.Take(4).Select(url=>Short(url)));
                        }
                        if (lines.Count==0) { Alert(L.T("Совместимые настройки не найдены.")); return; }
                        if (!Confirm(String.Join(Environment.NewLine,lines)+Environment.NewLine+L.T("Сохранить")+"?")) return;
                        if (data.Locale!=null) p.Locale=data.Locale;
                        if (data.Engine!=null) p.Engine=data.Engine;
                        foreach(string url in sites) p.Bookmarks.Add(new Link(new Uri(url).Host,url));
                        b.Changed();
                        busy=false;
                        Close();
                    }
                    catch (Exception) { Alert(L.T("Не удалось прочитать файл. Проверьте формат и закройте исходный браузер.")); }
                    finally { busy=false; }
                }
            }
        }
    }
}
