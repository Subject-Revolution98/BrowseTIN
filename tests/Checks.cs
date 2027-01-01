using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace BrowseTIN
{
    internal static class Checks
    {
        static int checks;
        internal static void Check(bool success, string title)
        {
            if (!success) throw new InvalidOperationException("Failed: " + title);
            checks++;
        }

        static void TestModel(string profile)
        {
            Check(WidgetCatalog.Keys.Length==20 && WidgetCatalog.Keys.Distinct().Count()==20 &&
                WidgetCatalog.Names.Length==20,"twenty distinct widget definitions");
            Check(WidgetCatalog.IsExtra("calendar") && !WidgetCatalog.IsExtra("clock") && !WidgetCatalog.IsExtra("unknown"),"widget filtering");
            Check(Math.Abs(WidgetCatalog.ConvertValue(1,0)-1.609344)<0.000001 &&
                Math.Abs(WidgetCatalog.ConvertValue(32,3))<0.000001,"widget conversions");
            Check(WidgetCatalog.WordCount("one  two\nthree")==3,"widget word count");
            Check(new DateTime(2026,12,28).ToString("dd MMMM",System.Globalization.CultureInfo.GetCultureInfo("uk-UA")).Contains("груд"),"full Ukrainian month format");
            L.Use("uk");
            Check(new DateTime(2026,12,28).ToString("dd MMMM",L.Culture).ToLower(L.Culture).Contains("груд"),"full Ukrainian month");
            L.Use("ru");
            Check(Address.Resolve("  example.org/a ", "Google",true)=="https://example.org/a","web address");
            Check(Address.Resolve("пример.укр", "Google",true).StartsWith("https://"),"IDN");
            Check(Address.Resolve("localhost:5000/test", "Google",true)=="http://localhost:5000/test","localhost");
            Check(Address.Resolve("127.0.0.1:3000", "Google",true)=="http://127.0.0.1:3000/","loopback");
            Check(Address.Resolve("http://example.org", "Google",true)=="http://example.org/","explicit http");
            Check(Address.Resolve("кот & пёс", "DuckDuckGo",true)=="https://duckduckgo.com/?q="+Uri.EscapeDataString("кот & пёс"),"search");
            Check(Address.Resolve("some words","Bing",false)==null,"link must be URL");
            foreach (string bad in new[]{"","   ","file:///C:/hello","ftp://example.org","https://user:pass@example.org/",
                "javascript:alert(1)","data:text/html,test","https://","https://x.com/\nexample.org","mailto:user@example.org"})
                Check(Address.Resolve(bad,"Google",true)==null,"reject "+bad);
            var p=new Preferences();
            p.Toggle("Site","https://example.org/");
            Check(p.Marked("https://example.org/"),"bookmark");
            string file=Path.Combine(profile,"test.json");
            p.Save(file);
            p=Preferences.Load(file);
            Check(p.Marked("https://example.org/"),"restore bookmark");
            p.Toggle("Site","https://example.org/");
            Check(!p.Marked("https://example.org/"),"remove bookmark");
            for(int i=0;i<170;i++) p.Visit("Test","https://example.org/"+i);
            p.Visit("Updated","https://example.org/168");
            Check(p.History.Count==150 && p.History[0].Name=="Updated","history limit and order");
            p.KeepHistory=false;
            p.Visit("Ignored","https://example.org/extra");
            p.Shortcuts.Clear();
            p.Save(file);
            p=Preferences.Load(file);
            Check(p.History[0].Name=="Updated" && p.Shortcuts.Count==0,"settings and history");
            DateTime now=DateTime.UtcNow;
            Tab one=new Tab(), two=new Tab();
            one.HiddenAt=now.AddMinutes(-2);
            Check(Browser.ReadyToSleep(one,two,now),"idle tab sleeps");
            Check(!Browser.ReadyToSleep(one,one,now),"current tab stays awake");
            Check(Browser.ShouldLowerMemoryTarget(one,two,true,false),"background low target");
            Check(!Browser.ShouldLowerMemoryTarget(one,one,true,false),"active normal default");
            Check(!Browser.ShouldLowerMemoryTarget(one,two,false,false),"memory saver off");
            Check(Browser.ShouldLowerMemoryTarget(one,one,true,true),"active low explicit opt-in");
            one.Playing=true;
            Check(!Browser.ShouldLowerMemoryTarget(one,two,true,false),"background audio stays normal");
            one.Playing=false;
            one.Transfers=1;
            Check(!Browser.ShouldLowerMemoryTarget(one,one,true,true),"download stays normal");
            one.Transfers=0;
            one.Busy=true;
            Check(!Browser.ReadyToSleep(one,two,now),"busy tab");
            one.Busy=false;
            one.Playing=true;
            Check(!Browser.ReadyToSleep(one,two,now),"playing tab");
            one.Playing=false;
            one.HiddenAt=now.AddSeconds(-59);
            Check(!Browser.ReadyToSleep(one,two,now),"delay");
            Check(Browser.ReadyToSleep(one,two,now,15),"short sleep delay");
            Check(!Browser.ReadyToSleep(one,two,now,300),"long sleep delay");
            one.RetryAt=now.AddSeconds(5);
            Check(!Browser.ReadyToSleep(one,two,now,15),"do not retry immediately");
            one.RetryAt=DateTime.MinValue;
            one.Transfers=1;
            Check(!Browser.ReadyToSleep(one,two,now,15),"keep download awake");
            one.Transfers=0;
            Check(Browser.ReadyToSleep(one,null,now,15),"minimized window");
            one.Sleeping=true;
            Check(!Browser.ReadyToSleep(one,null,now,15),"skip suspended tabs");
            File.WriteAllText(file,"{\"Engine\":\"Google\",\"KeepHistory\":true,\"LightVideo\":true}");
            p=Preferences.Load(file);
            Check(p.Animate && p.SleepSeconds==60 && !p.CustomImage && !p.LowMemoryActive,"compatible preferences");
            Check(typeof(Preferences).GetProperty("LightVideo")==null && p.KeepHistory,"retired flag ignored in legacy profile");
            p.SleepSeconds=15;p.Animate=false;p.LowMemoryActive=true;
            p.Save(file);
            p=Preferences.Load(file);
            Check(p.SleepSeconds==15 && !p.Animate && p.LowMemoryActive,"remember performance settings");
        }

        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string file,out IntPtr db);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_exec(IntPtr db,string sql,IntPtr callback,IntPtr arg,IntPtr error);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);

        static void TestUpgrade(string dir)
        {
            var file=Path.Combine(dir,"legacy.json");
            File.WriteAllText(file,"{\"Engine\":\"Bing\",\"ShowLinks\":false,\"Animate\":false}");
            var profile=Preferences.Load(file);
            Check(!profile.PrepareNextPage && !new Preferences().PrepareNextPage,"no automatic web engine");
            string proxy;
            Check(NetworkPrivacy.TryProxy("https://proxy.example:443",out proxy) && proxy=="https://proxy.example:443","valid proxy");
            Check(NetworkPrivacy.TryProxy("socks5://127.0.0.1:9050",out proxy) && proxy=="socks5://127.0.0.1:9050","valid socks5 proxy");
            Check(NetworkPrivacy.BrowserArguments("")=="","system network default");
            Check(NetworkPrivacy.BrowserArguments("https://proxy.example:443")=="--proxy-server=https://proxy.example:443","proxy flag");
            bool invalidProxy=false;
            try { NetworkPrivacy.BrowserArguments("https://proxy.example:0"); }
            catch (ArgumentException) { invalidProxy=true; }
            Check(invalidProxy,"invalid proxy cannot silently fall back");
            var privateProfile=new Preferences {ProxyEndpoint="https://proxy.example:443",BlockSensitivePermissions=true};
            var privateFile=Path.Combine(dir,"privacy.json");
            privateProfile.Save(privateFile);
            privateProfile=Preferences.Load(privateFile);
            Check(privateProfile.ProxyEndpoint=="https://proxy.example:443" && privateProfile.BlockSensitivePermissions,
                "privacy preferences round trip");
            foreach(string bad in new[]{"https://a:b@example.com:443","https://proxy.example:0","https://proxy.example:65536","https://a:443 --no-sandbox","https://a:443;direct://","file://a:443","https://a:443/path","https://a:443?x=1","https://a:443%20"})
                Check(!NetworkPrivacy.TryProxy(bad,out proxy),"reject proxy "+bad);
            int duration;
            Check(Browser.TryDuration("00:01",out duration) && duration==1 && Browser.TryDuration("180:00",out duration) && duration==10800,"time limits");
            foreach (string invalid in new[]{"-1","00:00","180:01","1:60","abc","","1:2:3","1:5","181","999999999999999"})
                Check(!Browser.TryDuration(invalid,out duration),"reject invalid time "+invalid);
            Check(!profile.Welcomed && profile.Engine=="Bing" && !profile.ShowLinks && profile.Notes.Count==0,"upgrade");
            profile.Notes.Add(new Note{Body="unique-private-text\r\n第二行"});
            profile.Locale="uk";
            profile.Nick="Test user";
            profile.Welcomed=true;
            var beforeEdit=profile.Snapshot();
            profile.Notes[0].Body="changed";
            profile.Nick="changed";
            Check(beforeEdit.Nick=="Test user" && beforeEdit.Notes[0].Body.EndsWith("第二行"),"immutable background snapshot");
            beforeEdit.Save(file);
            Check(File.ReadAllText(file).StartsWith("BTIN3") && !File.ReadAllText(file).Contains("unique-private-text"),"protected notes");
            profile=Preferences.Load(file);
            Check(profile.Welcomed && profile.Locale=="uk" && profile.Notes.Single().Body.EndsWith("第二行"),"protected roundtrip");
            Check(profile.Notes[0].ToString()=="unique-private-text","note title");
            File.WriteAllText(file,"BTIN3not-a-profile");
            bool rejected=false;
            try { Preferences.Load(file); } catch (System.Security.Cryptography.CryptographicException) { rejected=true; }
            Check(rejected && File.ReadAllText(file)=="BTIN3not-a-profile","invalid protected file preserved");

            foreach(string s in new[]{"a","user/..","a/b?evil","https://github.com.evil/x/y","x/y/z","x/#"})
                Check(Community.Url(s,1)==null,"reject repository "+s);
            Check(Community.Url("org/re_po",0)=="https://github.com/org/re_po/issues/new?template=feature.yml","feature form");
            Check(Community.Url("org/re_po",1).EndsWith("issues/new?template=bug.yml"),"bug form");
            Check(Community.Url("org/re_po",2).EndsWith("/discussions"),"discussions");
            Check(Community.Url("",0).Contains("Subject-Revolution98/BrowseTIN"),"default BrowseTIN repository");
            Check(Community.Url("https://github.com/Subject-Revolution98/BrowseTIN/releases/tag/v0.3.1",1).EndsWith("BrowseTIN/issues/new?template=bug.yml"),"release URL maps to repository");
            string draft=Community.IssueDraft("",true,"Topic & test","Step 1","Result");
            Check(draft.Contains("title=Topic%20%26%20test") && draft.Contains("version=BrowseTIN%200.3.2beta2-r7") && draft.Contains("steps=Step%201") && draft.Contains("result=Result"),"pre-filled bug form");
            Check(Community.IssueDraft("",false,"","a","b")==null,"require draft subject");
            Check(ThemeColors.Normalize("#ab00cd","#000000")=="#AB00CD" && ThemeColors.Normalize("red","#000000")=="#000000","validate saved theme colors");
            Check(ThemeColors.Hex(ThemeColors.Parse("#AA2277","#000000"))=="#AA2277","theme color roundtrip");
            string[] paths={"a.html","Bookmarks","firefox.json","history.csv","tabs.txt"};
            paths=paths.Select(n=>Path.Combine(dir,n)).ToArray();
            File.WriteAllText(paths[0],"<DL><DT><A HREF=\"https://one.org/\">A &amp; B</A><DT><A HREF='javascript:test'>bad</A></DL>");
            File.WriteAllText(paths[1],"{\"roots\":{\"x\":{\"children\":[{\"name\":\"Two\",\"url\":\"https://two.org/\"}]}}}");
            File.WriteAllText(paths[2],"{\"children\":[{\"uri\":\"https://three.org\",\"title\":\"Three\"}]}");
            File.WriteAllText(paths[3],"url,title\r\nhttps://four.org/,\"Four, four\"");
            File.WriteAllText(paths[4],"https://five.org/\nhttps://two.org\nfile:///test\nhttps://a:b@example.org");
            var links=Transfer.Read(paths,false).Links;
            Check(links.Count==5 && links.First().Name=="A & B" && links.Last().Name=="five.org","merge and deduplicate formats");
            Check(links[1].Name=="Two" && links[2].Name=="Three" && links[3].Name=="Four, four","JSON, CSV");
            string nested=Path.Combine(dir,"nested.html");
            File.WriteAllText(nested,"<DL><DT><H3>News &amp; sports</H3><DL><DT><H3>Local</H3><DL><DT><A HREF=\"https://example.org/a?x=1&amp;y=2\">A &lt; B</A></DL></DL><DT><A HREF=https://other.org/>Root</A></DL>");
            var tree=Transfer.Read(new[]{nested},false).Links;
            Check(tree.Count==2 && tree[0].FolderLabel=="News & sports / Local" && tree[0].Name=="A < B" && tree[1].Folders.Length==0,"HTML folder hierarchy and attributes");
            string exported=Path.Combine(dir,"export.html");
            File.WriteAllText(exported,Transfer.ExportBookmarks(tree));
            var roundtrip=Transfer.Read(new[]{exported},false).Links;
            Check(roundtrip.Count==2 && roundtrip.Any(l=>l.Name=="A < B" && l.FolderLabel=="News & sports / Local" && l.Url.Contains("x=1&y=2")),"bookmark HTML export roundtrip");
            File.WriteAllText(nested,"{\"roots\":{\"bookmark_bar\":{\"name\":\"Bar\",\"children\":[{\"name\":\"Work\",\"children\":[{\"name\":\"Example\",\"url\":\"https://example.org/\"}]}]}}}");
            Check(Transfer.Read(new[]{nested},false).Links.Single().FolderLabel=="Bar / Work","Chromium nested bookmark folders");
            var privateSettings=Browser.PrivateSettings(new Preferences{Repo="private",Nick="Owner",ProxyEndpoint="socks5://127.0.0.1:9050"});
            Check(privateSettings.StrictTracking && privateSettings.BlockSensitivePermissions && !privateSettings.KeepHistory &&
                privateSettings.HttpsOnly && privateSettings.ProxyEndpoint=="socks5://127.0.0.1:9050" && privateSettings.Nick=="" && privateSettings.Repo=="","private preferences isolate data and preserve proxy");
            Check(NetworkPrivacy.Upgrade("http://example.org/a")=="https://example.org/a","HTTPS-only upgrades remote address");
            Check(NetworkPrivacy.Upgrade("http://localhost:5000/")=="http://localhost:5000/" &&
                !NetworkPrivacy.InsecureRemote("http://127.0.0.1:8080/"),"HTTPS-only allows loopback");
            Check(NetworkPrivacy.InsecureRemote("http://example.org/") && !NetworkPrivacy.InsecureRemote("https://example.org/"),"HTTPS-only navigation guard");
            string pref=Path.Combine(dir,"Preferences");
            File.WriteAllText(pref,"{\"intl\":{\"app_locale\":\"uk-UA\"},\"homepage\":\"https://example.org/\",\"session\":{\"startup_urls\":[\"file:///bad\",\"https://example.test/\"]}}");
            var options=ImportOptions.Read(pref);
            Check(options.Locale=="uk" && options.Sites.Count==2,"Chromium settings");
            pref=Path.Combine(dir,"prefs.js");
            File.WriteAllText(pref,"user_pref(\"browser.search.defaultenginename\", \"DuckDuckGo\");\nuser_pref(\"browser.startup.homepage\", \"https://one.org|https://two.org\");\nuser_pref(\"intl.locale.requested\", \"it-IT\");");
            options=ImportOptions.Read(pref);
            Check(options.Locale=="it" && options.Engine=="DuckDuckGo" && options.Sites.Count==2,"Firefox settings");
            foreach(bool firefox in new[]{true,false})
            {
                string dbfile=Path.Combine(dir,firefox?"places.sqlite":"History");
                IntPtr db;
                Check(sqlite3_open16(dbfile,out db)==0,"create synthetic database");
                string sql=firefox?"CREATE TABLE moz_places(id,url,title,last_visit_date); INSERT INTO moz_places VALUES (1,'https://example.org/','Site',1); CREATE TABLE moz_bookmarks(type,fk,title,dateAdded); INSERT INTO moz_bookmarks VALUES(1,1,'Bookmark',1);" :
                    "CREATE TABLE urls(url,title,last_visit_time); INSERT INTO urls VALUES('https://example.org/','Site',1);";
                try { Check(sqlite3_exec(db,sql,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0,"seed synthetic history"); }
                finally { sqlite3_close(db); }
                var before=File.ReadAllBytes(dbfile);
                Check(Transfer.Read(new[]{dbfile},true).Links.Single().Name=="Site","history query");
                if (firefox) Check(Transfer.Read(new[]{dbfile},false).Links.Single().Name=="Bookmark","places bookmarks");
                Check(before.SequenceEqual(File.ReadAllBytes(dbfile)),"unchanged source database");
            }
            // Import only selected categories from a synthetic profile; source is unchanged.
            var profileFolder=Path.Combine(dir,"synthetic-profile");
            Directory.CreateDirectory(profileFolder);
            string bookmarkPath=Path.Combine(profileFolder,"Bookmarks");
            string settingsPath=Path.Combine(profileFolder,"Preferences");
            string bookmarkJson="{\"roots\":{\"bookmark_bar\":{\"children\":[{\"name\":\"Example\",\"url\":\"https://example.org/\"}]}}}";
            File.WriteAllText(bookmarkPath,bookmarkJson);
            File.WriteAllText(settingsPath,"{\"intl\":{\"app_locale\":\"uk-UA\"}}");
            var selectedBatch=ProfileImportBatch.Read(profileFolder,false,true,false,false);
            Check(selectedBatch.Bookmarks.Count==1 && selectedBatch.History.Count==0 &&
                selectedBatch.Options==null && selectedBatch.Warnings.Count==0,"profile selected categories");
            Check(File.ReadAllText(bookmarkPath)==bookmarkJson,"profile source unchanged");
            var checkedBatch=ProfileImportBatch.Read(profileFolder,false,false,true,true);
            Check(checkedBatch.Bookmarks.Count==0 && checkedBatch.Options.Locale=="uk" &&
                checkedBatch.Warnings.Count==1,"profile missing history is reported without losing settings");
            string manifest=Path.Combine(profileFolder,"manifest.json");
            File.WriteAllText(manifest,"{\"name\":\"Example\",\"version\":\"1.0\",\"manifest_version\":3,\"permissions\":[\"storage\"],\"host_permissions\":[\"https://example.org/*\"]}");
            var extension=ExtensionManifest.Read(profileFolder);
            Check(extension.Name=="Example" && extension.ManifestVersion==3 &&
                extension.Permissions.SequenceEqual(new[]{"storage","https://example.org/*"}),"extension manifest preview");
            File.WriteAllText(manifest,"{\"name\":\"Invalid\",\"version\":\"1.0\",\"manifest_version\":1}");
            bool invalidManifest=false;
            try { ExtensionManifest.Read(profileFolder); } catch(InvalidDataException) { invalidManifest=true; }
            Check(invalidManifest,"unsupported manifest version rejected");
            string extSource=Path.Combine(dir,"extension-source");
            Directory.CreateDirectory(Path.Combine(extSource,"_locales","en"));
            File.WriteAllText(Path.Combine(extSource,"manifest.json"),"{\"name\":\"__MSG_name__\",\"default_locale\":\"en\",\"version\":\"1.0\",\"manifest_version\":3,\"content_scripts\":[{\"matches\":[\"https://example.org/*\"]}]}");
            File.WriteAllText(Path.Combine(extSource,"_locales","en","messages.json"),"{\"name\":{\"message\":\"Localized extension\"}}");
            var local=ExtensionManifest.Read(extSource);
            Check(local.Name=="Localized extension" && local.Permissions.Contains("https://example.org/*"),"localized manifest and content script permission preview");
            string snapshot=ExtensionStore.Snapshot(extSource,dir);
            Check(snapshot!=extSource && File.Exists(Path.Combine(snapshot,"manifest.json")),"managed extension copied");
            Directory.CreateDirectory(Path.Combine(extSource,"_metadata"));
            File.WriteAllText(Path.Combine(extSource,"_metadata","verified_contents.json"),"{}");
            Check(snapshot==ExtensionStore.Snapshot(extSource,dir) && !Directory.Exists(Path.Combine(snapshot,"_metadata")),"identical extension reused, Chrome metadata excluded");
            string zipPath=Path.Combine(dir,"extension.zip");
            using(var stream=File.Create(zipPath))
            using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Create))
            using(var writer=new StreamWriter(zip.CreateEntry("extension/manifest.json").Open()))
                writer.Write("{\"name\":\"ZIP fixture\",\"version\":\"1.0\",\"manifest_version\":3}");
            string stageDir;
            using(var archive=ExtensionArchive.Open(zipPath,dir))
            {
                stageDir=Path.GetDirectoryName(archive.Folder);
                Check(ExtensionManifest.Read(archive.Folder).Name=="ZIP fixture","nested unpacked extension ZIP");
            }
            Check(!Directory.Exists(stageDir),"ZIP staging cleaned");
            using(var stream=File.Create(zipPath))
            using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Create))
            using(var writer=new StreamWriter(zip.CreateEntry("../escape.txt").Open())) writer.Write("invalid");
            bool escapeRejected=false;
            try { using(var archive=ExtensionArchive.Open(zipPath,dir)) { } } catch(InvalidDataException) { escapeRejected=true; }
            Check(escapeRejected && !File.Exists(Path.Combine(dir,"escape.txt")),"ZIP path traversal rejected");
            File.WriteAllText(Path.Combine(extSource,"sample.txt"),"changed");
            string updated=ExtensionStore.Snapshot(extSource,dir);
            Check(snapshot!=updated && !File.Exists(Path.Combine(snapshot,"sample.txt")),"source update does not alter snapshot");
            Check(Program.ProfileDirectory(dir,true)!=Program.ProfileDirectory(dir,false),"separate preview profile");
            string sessionFile=Path.Combine(dir,"session-state.json");
            var session=new Preferences {RestoreSession=true,SessionTabs=new List<Link>{
                new Link("One","https://one.example/"),new Link("Invalid","file:///test"),new Link("Two","https://two.example/")}};
            session.Save(sessionFile);
            var restored=Preferences.Load(sessionFile);
            Check(restored.RestoreSession && restored.SessionTabs.Count==2 && restored.SessionTabs[0].Name=="One","encrypted session restores only valid URLs");
            session.RestoreSession=false; session.Save(sessionFile);
            Check(Preferences.Load(sessionFile).SessionTabs.Count==0,"opt-out ignores previously saved session");
            var idle=new Tab {Url="https://example.org/"};
            Check(Browser.CanUnload(idle,null),"background tab unload allowed");
            Check(!Browser.CanUnload(idle,idle),"active tab never unloaded");
            idle.Playing=true;
            Check(!Browser.CanUnload(idle,null),"playing tab never unloaded");
            idle.Playing=false; idle.Transfers=1;
            Check(!Browser.CanUnload(idle,null),"downloading tab never unloaded");
            idle.Transfers=0; idle.Busy=true;
            Check(!Browser.CanUnload(idle,null),"navigating tab never unloaded");
            using(var reader=new StreamReader(typeof(L).Assembly.GetManifestResourceStream("Languages.txt")))
            {
                string line;
                int count=0;
                while((line=reader.ReadLine())!=null)
                {
                    if(line.StartsWith("#") || line=="") continue;
                    var fields=line.Replace("\\s"," ").Replace("\\r\\n","\r\n").Split('\t');
                    for (int i=0;i<L.Codes.Length;i++)
                    {
                        L.Use(L.Codes[i]);
                        if (L.T(fields[0])!=fields[i] || fields[i].Length==0) throw new InvalidDataException(fields[0]);
                        String.Format(fields[i],0,1,2,3,4,5);
                    }
                    count++;
                }
                L.Use("ru");
                Check(count>=198,"localized strings in all six languages");
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            var watch=Stopwatch.StartNew();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid().ToString("N"));
            bool privateEngine=args.Length==1 && args[0]=="--private-engine";
            bool engine = args.Length==1 && args[0]=="--engine";
            try
            {
                TestModel(dir);
                TestUpgrade(dir);
                using(var browser = new Browser(privateEngine?Path.Combine(dir,"private-test"):dir,true,privateEngine))
                {
                    browser.StartPosition=FormStartPosition.Manual;
                    browser.WindowState=FormWindowState.Normal;
                    browser.ShowInTaskbar=false;
                    browser.Location=new Point(-12000,-12000);
                    browser.Shown += async delegate {
                        try
                        {
                            await Task.Yield();
                            if(privateEngine) { Console.WriteLine(await browser.CheckPrivateEngine()); return; }
                            browser.CheckLayout(watch);
                            await browser.CheckInteractions();
                            browser.CheckWidgetUI();
                            browser.CheckHomePins();
                            await browser.CheckStudio();
                            browser.CheckLazySession();
                            if (engine) Console.WriteLine(await browser.CheckEngine());
                        }
                        catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode=1; }
                        finally { browser.Close(); }
                    };
                    Application.Run(browser);
                }
                if (Environment.ExitCode==0) Console.WriteLine("OK: {0} checks",checks);
                return Environment.ExitCode;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
            finally
            {
                if (!engine && !privateEngine && Directory.Exists(dir)) Directory.Delete(dir,true);
            }
        }
    }

    internal sealed partial class Browser
    {
        static void Measure(int count)
        {
            using (var p = Process.GetCurrentProcess())
                Console.WriteLine("{0} blank tab(s): {1:F1} MiB working set, {2:F1} MiB private bytes",
                    count,p.WorkingSet64/1048576.0,p.PrivateMemorySize64/1048576.0);
        }

        internal void CheckLayout(Stopwatch clock)
        {
            Checks.Check(active.Home && engine==null && tabs.Count==1, "cold start");
            Console.WriteLine("UI ready in test process (including model checks): {0} ms",clock.ElapsedMilliseconds);
            Measure(1);
            Size=new Size(Px(1280),Px(830));
            for(int i=1;i<20;i++) Shortcut(Keys.Control | Keys.T)();
            Update();
            Checks.Check(tabs.Count==20 && engine==null && !sleeper.Enabled, "no WebView for 20 blank tabs");
            Measure(20);
            Shortcut(Keys.Control|Keys.D1)();
            Checks.Check(active==tabs[0],"select by number");
            Shortcut(Keys.Control|Keys.Shift|Keys.Tab)();
            Checks.Check(active==tabs[19],"wrap tabs");
            while(tabs.Count>1) Shortcut(Keys.Control | Keys.W)();
            Checks.Check(tabs.Count==1 && active==tabs[0],"close tabs");
            StopMotion();
            // Check the original full artwork mode as well as the pinned row below.
            pinsFolded=true;
            foreach(var s in new [] { new Size(1280,830), new Size(680,530), new Size(1920,1080) })
            {
                Size=new Size(Px(s.Width),Px(s.Height));
                LayoutPage();
                Checks.Check(quickTop+81 < H-50 && searchTop-76-logoHeight>=Header,"fit "+s);
                using (var bitmap=new Bitmap(Width,Height))
                {
                    DrawToBitmap(bitmap,ClientRectangle);
                    bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"start-"+s.Width+".png"));
                }
                Checks.Check(At(new Point(Px(cx+searchWidth/2-30),Px(searchTop+29)))!=null,"search button");
                var cached=banner;
                EnsureBanner();
                Checks.Check(cached!=null && Object.ReferenceEquals(cached,banner),"reuse artwork "+s);
            }
            pinsFolded=false;
            foreach(var size in new[]{new Size(680,530),new Size(800,650),new Size(1024,768),new Size(1280,830),new Size(1920,1080)})
            {
                Size=new Size(Px(size.Width),Px(size.Height));LayoutPage();
                CaptureWindow(this,"Pinned"+size.Width);
                Checks.Check(searchTop>=Header && quickTop+(SmallLinks?38:83)<PinTop && pinCards.Count>0,"pinned layout "+size.Width);
                foreach(var card in pinCards)
                    Checks.Check(card.Top>=Px(PinTop)-1 && card.Bottom<Px(H-52) &&
                        card.Controls.Cast<Control>().All(c=>card.ClientRectangle.Contains(c.Bounds)),"home pin "+card.Id);
            }
            float savedScale=scale;
            var min=MinimumSize;
            var oldAddress=address.Font;
            var oldSearch=search.Font;
            try
            {
                scale=1.25f;
                MinimumSize=new Size(Px(680),Px(530));
                Size=MinimumSize;
                address.Font=new Font("Segoe UI",14*scale,GraphicsUnit.Pixel);
                search.Font=new Font("Segoe UI",16*scale,GraphicsUnit.Pixel);
                LayoutPage();
                CaptureWindow(this,"compact125");
                Checks.Check(W>=679 && H>=529 && quickTop+38<PinTop && searchTop>=Header && search.Bounds.Bottom<Px(quickTop) && pinCards.All(c=>c.Bounds.Bottom<Px(H-52)),"125 percent geometry");
            }
            finally
            {
                scale=savedScale;
                MinimumSize=min;
                address.Font=oldAddress;
                search.Font=oldSearch;
            }
            pinsFolded=true;
            // Repeated layout at minimum width and when the logo is switched off.
            Size=new Size(Px(680),Px(530));
            bool originalArtwork=prefs.ShowArtwork;
            prefs.ShowArtwork=false;
            LayoutPage();
            Checks.Check(searchTop-76>=Header+22+42+34+8,"wordmark clear of timer without art");
            Checks.Check(quickTop+81<H-50,"shortcuts clear of footer without art");
            prefs.ShowArtwork=originalArtwork;
            LayoutPage();
            Checks.Check(!prefs.ShowArtwork || logoHeight*2.14f<=artworkLimit+1,
                "compact artwork clear of widgets");
            pinsFolded=false;LayoutPage();
        }

        void CaptureWindow(Form f,string name)
        {
            f.Refresh();
            using(var bitmap=new Bitmap(f.Width,f.Height))
            {
                f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));
                bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));
            }
        }
        internal void CheckHomePins()
        {
            var saved=prefs.HomeWidgets.ToList();
            var source=pinCards[0];
            var target=pinCards[2];
            var binding=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            Action<string,int> mouse=(name,x)=>typeof(Control).GetMethod(name,binding).Invoke(source,
                new object[]{new MouseEventArgs(MouseButtons.Left,1,x,Px(26),0)});
            int endX=target.Left-source.Left+Px(80);
            mouse("OnMouseDown",Px(80));mouse("OnMouseMove",endX);
            Checks.Check(heldPin==source && dropPin==target && movingPin,"drag highlights target");
            FinishPin(false);
            Checks.Check(prefs.HomeWidgets.SequenceEqual(saved),"cancel pin move");
            mouse("OnMouseDown",Px(80));mouse("OnMouseMove",endX);mouse("OnMouseUp",endX);
            Flush();
            var reordered=Preferences.Load(file).HomeWidgets;
            Checks.Check(pinCards[2]==source && !source.IsDisposed,"drag preserves card controls");
            Checks.Check(reordered.SequenceEqual(new[]{"todo","progress","calendar"}),"drag order persists");
            Checks.Check(MergePins(reordered,new[]{"calendar","todo","calculator","calculator"}).SequenceEqual(new[]{"todo","calendar","calculator"}),"preserve order in picker");
            prefs.LockWidgets=true;MovePin("calendar",0);
            Checks.Check(pinCards[2]==source && !source.IsDisposed,"drag preserves card controls");
            Checks.Check(reordered.SequenceEqual(prefs.HomeWidgets),"lock prevents movement");
            prefs.LockWidgets=false;
            TogglePin(6);Checks.Check(prefs.HomeWidgets.Last()=="calculator" && pinCards.Any(c=>c.Id==6),"add pin and reveal its page");
            MovePin("calculator",0);Checks.Check(pinOffset==0 && pinCards[0].Id==6,"move pin across pages");
            TogglePin(6);
            MovePin("calendar",0);
            prefs.WidgetColumns=2;LayoutPins();
            Checks.Check(pinCards.Count==2,"limited pin row");
            prefs.WidgetColumns=0;LayoutPins();
            var tasks=pinCards.Single(c=>c.Id==7);
            Descendants(tasks).OfType<Input>().Single().Text="BrowseTIN";
            Descendants(tasks).OfType<Tile>().Single(t=>t.Text=="+").PerformClick();
            Checks.Check(prefs.DashboardTasks=="BrowseTIN","add home task");
            Descendants(tasks).OfType<CheckBox>().Single().Checked=true;
            Checks.Check(prefs.DashboardTasks=="✓ BrowseTIN","check task on home");
            Descendants(tasks).OfType<Tile>().Single(t=>t.Text=="×").PerformClick();
            Checks.Check(prefs.DashboardTasks=="","remove task on home");
            var flags=Enumerable.Range(0,4).Select(WidgetEnabled).ToArray();
            Exception error=null;
            CaptureWindow(this,"BeforePin");
            var open=At(new Point(Px(cx-66),Px(H-34)));
            Checks.Check(open!=null && open.Tip==L.T("Виджеты на главной"),"home picker action");
            BeginInvoke(new Action(delegate{
                var picker=Application.OpenForms.Cast<Form>().Last();
                try
                {
                    Descendants(picker).OfType<Tile>().Single(t=>t.Text==L.T("Все виджеты")).PerformClick();
                    Descendants(picker).OfType<Tile>().Single(t=>t.Text==L.T("Сохранить")).PerformClick();
                }
                catch(Exception ex){error=ex;picker.Close();}
            }));
            open.Click(); if(error!=null)throw error;
            Flush();
            Checks.Check(Preferences.Load(file).HomeWidgets.Count==20 && prefs.ShowFocus && prefs.Greet && prefs.ShowClock && prefs.ShowNotes,"all twenty saved on home");
            pinOffset=0;LayoutPins();
            var ids=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<(20+pinColumns-1)/pinColumns;i++){
                foreach(var card in pinCards){
                    ids.Add(card.Id);
                    Checks.Check(card.Controls.Cast<Control>().All(ctrl=>card.ClientRectangle.Contains(ctrl.Bounds)),"home card fits "+card.Id);
                }
                ChangePins(1);
            }
            Checks.Check(ids.Count==20 && engine==null,"page through home widgets without WebView2");
            var savedGrid=GridState();
            var originalSize=Size;
            prefs.WidgetRows=2;prefs.WidgetColumns=3;
            float gridScale=scale;
            Size=new Size(Px(1280),Px(980));
            // Windows can clamp a top-level form to the desktop's maximum tracking size.
            // Exercise the compact case, then fit the full logical grid in the available pixels.
            Console.WriteLine("Grid test requested 1280x980, got {0}x{1} at {2}",W,H,scale);
            if(H<790)
            {
                pinOffset=0;LayoutPage();
                Checks.Check(pinRows==1 && pinCards.Count>0,"short desktop fits one row");
            }
            if(H<790 || W<974)
                scale=Math.Min(ClientSize.Width/1280f,ClientSize.Height/980f);
            pinOffset=0;LayoutPage();
            var initial=GridState();
            ToggleWidth("notes");
            Checks.Check(pinRows==2 && pinStarts.Count>1 && pinCards.Single(c=>c.Id==2).Width>Px(560),"two-row grid with a wide card");
            CaptureWindow(this,"HomeGrid");
            Checks.Check(pinCards.All(a=>pinCards.All(b=>a==b || !a.Bounds.IntersectsWith(b.Bounds))),"grid spaces");
            UndoGrid();
            Checks.Check(GridState()==initial,"restore after resize");
            Checks.Check(!RestoreGrid("bogus|notes|1|2|0|0",false) && initial==GridState(),"reject corrupt layout");
            prefs.WideCards=new System.Collections.Generic.List<string>{"clock","calendar","todo","words","progress"};
            prefs.WidgetRows=3;
            pinOffset=0;LayoutPage();
            prefs.DeskOne=GridState();Changed();Flush();
            var rowSettings=Preferences.Load(file);
            Checks.Check(rowSettings.DeskOne==GridState() && rowSettings.WidgetRows==3 && rowSettings.WideCards.SequenceEqual(prefs.WideCards),"persist custom grid");
            ids.Clear();
            var firstCard=pinCards[0];
            for(int p=0;p<pinStarts.Count;p++)
            {
                Checks.Check(pinPage==p && pinCards.All(a=>a.Left>=0 && a.Right<=ClientSize.Width && a.Top>=Px(PinTop)-1 &&
                    a.Bottom<Px(H-52) && pinCards.All(b=>a==b || !a.Bounds.IntersectsWith(b.Bounds))),"mixed-width page "+p);
                foreach(var tile in pinCards)Checks.Check(ids.Add(tile.Id),"unique card "+tile.Id);
                ChangePins(1);
            }
            Checks.Check(ids.Count==20 && pinCards[0]==firstCard && !firstCard.IsDisposed,"wrap and reuse hidden cards");
            scale=gridScale;
            prefs.WidgetColumns=1;
            Size=new Size(Px(680),Px(530));LayoutPage();
            Checks.Check(pinRows==1 && pinCards.Count==1 && pinStarts.Count==20,"collapse wide cards");
            Size=originalSize;
            Checks.Check(RestoreGrid(savedGrid,false) && engine==null,"grid restores without engine");
            prefs.DeskOne=null;gridUndo.Clear();
            var personal=new Preferences {Wallpaper=3,WallpaperId=Guid.NewGuid()};
            Checks.Check(PrivateSettings(personal).Wallpaper!=3 && PrivateSettings(personal).WallpaperId==Guid.Empty,"private wallpaper isolation");
            var samplePath=Path.Combine(root,"sample-wallpaper.png");
            using(var png=new Bitmap(2048,1024))
            {
                using(var brush=Graphics.FromImage(png)){brush.Clear(Color.Tomato);}
                png.Save(samplePath,System.Drawing.Imaging.ImageFormat.Png);
            }
            using(var copy=LoadBackground(samplePath,false))
            {
                Checks.Check(copy.Width==1920 && copy.Height==960 && copy.GetPixel(100,100).R>224,"local wallpaper scales with aspect ratio");
                copy.Save(WallpaperFile(personal.WallpaperId),System.Drawing.Imaging.ImageFormat.Jpeg);
            }
            int previousWallpaper=prefs.Wallpaper;
            prefs.WallpaperId=personal.WallpaperId;prefs.Wallpaper=3;
            using(var loadedWall=ReadWallpaper())
                Checks.Check(loadedWall.Width==1920 && loadedWall.Height==960,"read private copy of local wallpaper");
            prefs.WallpaperId=Guid.Empty;prefs.Wallpaper=previousWallpaper;
            bool hadMotion=systemMotion,hadSky=skyActive,hadAnimations=prefs.Animate;
            prefs.LiveSky=true;systemMotion=skyActive=prefs.Animate=true;
            Checks.Check(ShowSky,"active sky");
            skyActive=false;Checks.Check(!ShowSky,"inactive sky");
            skyActive=true;prefs.Animate=false;Checks.Check(!ShowSky,"respect reduced motion");
            prefs.LiveSky=false;systemMotion=hadMotion;skyActive=hadSky;prefs.Animate=hadAnimations;
            prefs.HomeWidgets=saved;
            for(int i=0;i<4;i++) WidgetEnabled(i,flags[i]);
            pinOffset=0;LayoutPage();Changed();Flush();
            var reused=pinCards.ToArray();
            NewTab(null);
            Checks.Check(pinCards.SequenceEqual(reused) && !mediaClock.Enabled,"reuse home controls and keep media timer off");
            CloseTab(active);
            FoldPins();
            Checks.Check(!pinClock.Enabled && pinCards.All(c=>!c.Visible),"fold stops widget updates");
            FoldPins();
        }
        internal void CheckWidgetUI()
        {
            var original=Enumerable.Range(0,20).Select(WidgetEnabled).ToArray();
            Exception error=null;
            BeginInvoke(new Action(delegate {
                var panel=Application.OpenForms.Cast<Form>().Last();
                try
                {
                    CaptureWindow(panel,"Board");
                    BeginInvoke(new Action(delegate {
                        var picker=Application.OpenForms.Cast<Form>().Last();
                        try
                        {
                            CaptureWindow(picker,"Picker");
                            var choices=Descendants(picker).OfType<WidgetChoice>().ToArray();
                            Checks.Check(choices.Length==20,"20 widget choices");
                            var query=Descendants(picker).OfType<Input>().Single();
                            query.Text=L.T("Календарь");
                            Checks.Check(choices.Count(c=>c.Visible)==1,"filter by name");
                            query.Clear();
                            Descendants(picker).OfType<Tile>().Single(t=>t.Text==L.T("Все виджеты")).PerformClick();
                            Descendants(picker).OfType<Tile>().Single(t=>t.Text==L.T("Сохранить")).PerformClick();
                        }
                        catch(Exception e){error=e;picker.Close();}
                    }));
                    Descendants(panel).OfType<Tile>().Single(t=>t.Text==L.T("Выбрать виджеты")).PerformClick();
                    if(error!=null) return;
                    var cards=Descendants(panel).OfType<WidgetCard>().ToArray();
                    Checks.Check(cards.Length==20,"20 dashboard cards");
                    foreach(var card in cards)
                    {
                        Checks.Check(card.Controls.Cast<Control>().All(x=>card.ClientRectangle.Contains(x.Bounds)),"card fits "+card.Id);
                        foreach(var row in card.Controls.OfType<FlowLayoutPanel>())
                            Checks.Check(row.Controls.Cast<Control>().All(x=>row.ClientRectangle.Contains(x.Bounds)),"row fits "+card.Id);
                    }
                    var numbers=cards[6].Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<TextBox>().ToArray();
                    numbers[0].Text="12";numbers[1].Text="7";
                    Checks.Check(cards[6].Controls.OfType<Label>().Single().Text=="= 19","calculator display");
                    var text=cards[19].Controls.OfType<TextBox>().Single();
                    text.Text="a b c";
                    Checks.Check(cards[19].Controls.OfType<Label>().Single().Text.StartsWith("3 "),"live word count");
                    var pane=(FlowLayoutPanel)cards[0].Parent;
                    foreach(int i in new[]{6,12,19}) {pane.ScrollControlIntoView(cards[i]);CaptureWindow(panel,"Board"+i);}
                    panel.ClientSize=new Size(Px(540),Px(580));
                    pane.ScrollControlIntoView(cards[0]);
                    Checks.Check(cards.All(c=>c.Width<=pane.ClientSize.Width),"compact dashboard");
                    Checks.Check(engine==null,"native widgets do not start engine");
                }
                catch(Exception e){error=e;}
                finally {panel.Close();}
            }));
            OpenWidgets();
            for(int i=0;i<20;i++)WidgetEnabled(i,original[i]);
            if(error!=null)throw error;
        }
        internal async Task CheckInteractions()
        {
            Size=new Size(Px(1280),Px(830));
            SetAddress("https://example.org/");
            address.Text="unfinished search";
            addressEdited=true;
            SyncAddress("https://example.org/redirect");
            Checks.Check(address.Text=="unfinished search","redirect does not replace typed address");
            SetAddress("https://example.org/redirect");
            Checks.Check(!addressEdited && address.Text.EndsWith("/redirect"),"explicit address sync");
            SetAddress("");
            search.Text="мой черновик";
            NewTab(null);
            Checks.Check(search.Text=="","separate blank inputs");
            string text="поиск 2";
            search.Text=text;
            var held=active;
            MoveTab(held,tabs[0]);
            Checks.Check(active==held && tabs[0]==held && search.Text==text,"reorder while preserving selected tab");
            MoveTab(held,tabs[1]);
            Checks.Check(tabs[1]==held,"move back");
            ActivateTab(tabs[0]);
            Checks.Check(search.Text=="мой черновик","restore first draft");
            ActivateTab(tabs[1]);
            Checks.Check(search.Text==text,"restore second draft");
            Shortcut(Keys.Control|Keys.K)();
            Checks.Check(finder!=null && finder.Controls.Count==1,"open finder");
            int tall=finder.Height;
            finder.Controls[0].Text="GitHu";
            Checks.Check(finder.Controls[0].Text=="GitHu" && search.Text==text,"separate finder input");
            Checks.Check(finder.Height<tall,"finder shrinks when filtering");
            var picks=Matches("githu");
            Checks.Check(picks.Count>0 && picks[0].Url=="https://github.com/","find shortcut");
            Checks.Check(Matches("расход")[0].Kind=="Команда","find command");
            Checks.Check(Matches("javascript:alert(1)").Count==0,"no script in finder");
            Shortcut(Keys.Control|Keys.K)();
            Checks.Check(finder==null && engine==null,"local finder only");
            // Windows may skip WM_PAINT for a fully offscreen test window.
            using (var frame=new Bitmap(Width,Height)) DrawToBitmap(frame,ClientRectangle);
            var source=At(new Point(Px(117),Px(23)));
            var target=At(new Point(Px(332),Px(23)));
            Checks.Check(source!=null && target!=null && source.Drag==tabs[0] && target.Drag==tabs[1],"tab drag hit targets");
            var heldTab=tabs[0];
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,Px(117),Px(23),0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,Px(332),Px(23),0));
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,Px(332),Px(23),0));
            Checks.Check(tabs[1]==heldTab && active==tabs[0],"drag via header events");
            CloseTab(active);
            search.Text="";
            bool savedMotion=systemMotion;
            systemMotion=true;
            Ignite();
            Checks.Check(motion.Enabled,"start effect");
            StartLaunch();
            Checks.Check(launchAt>=0 && motion.Enabled,"launch animation starts");
            StartGreeting();
            Checks.Check(greetingAt>=0 && GreetingPhase()<1,"greeting starts on Home");
            await Task.Delay(1600);
            Checks.Check(launchAt<0 && LaunchPhase()==1,"launch stops");
            Checks.Check(greetingAt<0 && GreetingPhase()==1,"greeting settles");
            Checks.Check(!motion.Enabled && !sleeper.Enabled,"no idle animation loop");
            int paints=0;
            PaintEventHandler track=delegate { paints++; };
            Paint+=track;
            await Task.Delay(350);
            Paint-=track;
            Console.WriteLine("Idle window repaints in 350 ms: {0}",paints);
            Checks.Check(!motion.Enabled && !sleeper.Enabled && !saveTimer.Enabled,"idle timers stay off");
            prefs.Animate=false;
            Ignite();
            StartGreeting();
            StartLaunch();Checks.Check(!motion.Enabled && launchAt<0,"reduced motion");
            prefs.Animate=true;
            systemMotion=false;
            Checks.Check(!MotionAllowed,"default respects reduced motion");
            SetMotion(true);
            Checks.Check(Animated && prefs.AllowMotionOverride,"explicit application animation opt in");
            SetMotion(false);
            Checks.Check(!Animated && !prefs.AllowMotionOverride,"remove motion override");
            prefs.Animate=true;
            systemMotion=true;
            prefs.LaunchMotion=false;StartLaunch();
            Checks.Check(launchAt<0 && !motion.Enabled,"launch opt out");
            prefs.LaunchMotion=true;
            systemMotion=savedMotion;
            var builtIn=typeof(Browser).Assembly.GetManifestResourceStream("night.jpg");
            using (builtIn)
            using (var original=new MemoryStream())
            {
                builtIn.CopyTo(original);
                var preview=FitImage(original.ToArray());
                using (var image=new Bitmap(new MemoryStream(preview)))
                    Checks.Check(image.Width<=1200 && image.Height<=840,"bounded custom logo");
                Preferences.WriteSafely(CustomFile,preview);
            }
            prefs.CustomImage=true;
            DropBanner();
            EnsureBanner();
            Checks.Check(prefs.CustomImage && banner!=null,"render custom image");
            prefs.CustomImage=false;
            DropBanner();
            EnsureBanner();
            Checks.Check(!motion.Enabled && engine==null,"restored stock image");
        }

        static IEnumerable<Control> Descendants(Control box)
        {
            foreach(Control child in box.Controls)
            {
                yield return child;
                foreach(Control item in Descendants(child)) yield return item;
            }
        }

        void SubmitTimer(Action open,string value,bool apply)
        {
            Exception error=null;
            BeginInvoke(new Action(delegate {
                var dlg=Application.OpenForms.OfType<FocusDialog>().SingleOrDefault();
                try
                {
                    Checks.Check(dlg!=null,"time picker shown");
                    var field=dlg.Controls.OfType<Input>().Single();
                    var confirm=dlg.Controls.OfType<Tile>().Single(t=>t.Text==L.T("Сохранить"));
                    Checks.Check(field.Text==DurationText(Duration),"current duration shown");
                    field.Text="00:00";
                    Checks.Check(!confirm.Enabled,"reject zero");
                    field.Text="1:75";
                    Checks.Check(!confirm.Enabled,"reject bad seconds");
                    dlg.Controls.OfType<Tile>().Single(t=>t.Text=="15:00").PerformClick();
                    Checks.Check(field.Text=="15:00","preset updates editor");
                    dlg.Controls.OfType<Tile>().Single(t=>t.Text=="+").PerformClick();
                    Checks.Check(field.Text=="16:00","increase duration");
                    field.Text=value;
                    Checks.Check(confirm.Enabled,"valid typed time");
                    using (var image=new Bitmap(dlg.Width,dlg.Height))
                    {
                        dlg.DrawToBitmap(image,dlg.ClientRectangle);
                        image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Timer.png"));
                    }
                    if (apply) confirm.PerformClick();
                    else dlg.Close();
                }
                catch (Exception ex)
                {
                    error=ex;
                    if (dlg!=null) dlg.Close();
                }
            }));
            open();
            if (error!=null) throw error;
        }

        internal async Task CheckStudio()
        {
            bool savedMotion=systemMotion;
            systemMotion=true;
            prefs.Engine="DuckDuckGo";
            using(var studio=new Studio(this,Section.Welcome))
            {
                studio.StartPosition=FormStartPosition.Manual;
                studio.Location=new Point(-12000,-12000);
                studio.Show(this);
                foreach (Section section in Enum.GetValues(typeof(Section)))
                {
                    studio.ShowPage(section);
                    studio.Refresh();
                    if (section==Section.Welcome)
                    {
                        var begin=studio.Controls.OfType<Tile>().Single(t=>t.Text==L.T("Начать работу"));
                        Checks.Check(begin.Parent==studio && begin.Bottom<studio.ClientSize.Height,
                            "welcome start button always reachable");
                        using (var early=new Bitmap(studio.Width,studio.Height))
                        {
                            studio.DrawToBitmap(early,studio.ClientRectangle);
                            await Task.Delay(1860);
                            using(var late=new Bitmap(studio.Width,studio.Height))
                            {
                                studio.DrawToBitmap(late,studio.ClientRectangle);
                                int x=(int)(.110*studio.Width),y=(int)(.58*studio.Height);
                                Checks.Check(early.GetPixel(x,y)!=late.GetPixel(x,y),"welcome reveal changes pixels");
                            }
                        }
                    }
                    Checks.Check(Descendants(studio).OfType<Tile>().Any(),"page "+section);
                    if (section==Section.About)
                        Checks.Check(loaderReady && engine==null,"runtime version query configures loader without starting engine");
                    if(section==Section.Appearance)
                    {
                        var swatches=Descendants(studio).OfType<ThemeButton>().ToArray();
                        Checks.Check(swatches.Length==3,"three themes");
                        foreach(var swatch in swatches){
                            swatch.PerformClick();
                            CaptureWindow(this,"Scene"+swatch.Kind);
                            Checks.Check(prefs.Wallpaper==swatch.Kind && swatches.Count(x=>x.Selected)==1,"apply theme "+swatch.Kind);
                        }
                        swatches[1].PerformClick();
                    }
                    if (section==Section.Notes)
                    {
                        Descendants(studio).OfType<Tile>().Single(c=>c.Text.Contains("Новая заметка")).PerformClick();
                        var edit=Descendants(studio).OfType<TextBox>().Single(c=>c.Multiline);
                        edit.Text="BrowseTIN";
                        edit.AppendText("\r\nCtrl+K   •   Быстрый поиск");
                        Checks.Check(prefs.Notes.Count==1 && prefs.Notes.Single().Body==edit.Text,"note add and edit");
                        Flush();
                        Checks.Check(Preferences.Load(file).Notes.Single().Body==edit.Text,"saved note");
                    }
                    if (section==Section.Home)
                    {
                        var tile=Descendants(studio).OfType<Tile>().Single(c=>c.Switch && c.Text.Contains("Часы"));
                        tile.PerformClick();
                        Checks.Check(!prefs.ShowClock,"toggle widget");
                        tile.PerformClick();
                        var change=Descendants(studio).OfType<Tile>().Single(t=>t.Picker);
                        SubmitTimer(change.PerformClick,"17:32",true);
                        Checks.Check(Duration==1052 && change.Text=="17:32","apply from settings");
                        var loaded=Preferences.Load(file);
                        Checks.Check(loaded.FocusMinutes==17 && loaded.FocusRemainder==32,"persist custom time");
                        SetDuration(1500);
                    }
                    if (section==Section.Appearance || section==Section.Home || section==Section.Feedback || section==Section.Welcome || section==Section.General || section==Section.Notes || section==Section.About || section==Section.Import)
                    {
                        using(var picture=new Bitmap(studio.Width,studio.Height))
                        {
                            studio.DrawToBitmap(picture,studio.ClientRectangle);
                            picture.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,section+".png"));
                        }
                    }
                }
                foreach(var code in L.Codes)
                {
                    L.Use(code);
                    foreach(Section choice in new[]{Section.Welcome,Section.Appearance,Section.Home,Section.Speed,Section.Privacy,Section.General})
                    {
                        studio.ShowPage(choice);
                        foreach(var selector in Descendants(studio).OfType<Tile>().Where(t=>t.Picker))
                            Checks.Check(!selector.Parent.Controls.OfType<Label>().Any(l=>l.Bounds.IntersectsWith(selector.Bounds)),
                                "unobstructed selector "+code+" "+choice);
                    }
                    Checks.Check(studio.Text.Contains(L.T("Основные")) && Descendants(studio).OfType<Tile>().Count(t=>t.Picker)==3,"settings "+code);
                }
                L.Use("ru");
                int originalZoom=prefs.DefaultZoom;
                prefs.DefaultZoom=80;
                studio.ShowPage(Section.General);
                Checks.Check(Descendants(studio).OfType<Tile>().Any(t=>t.Picker && t.Text=="80%"),
                    "preserve non-preset zoom in settings");
                prefs.DefaultZoom=originalZoom;
                studio.Close();
            }
            systemMotion=savedMotion;
            using(var bitmap=new Bitmap(Width,Height)) DrawToBitmap(bitmap,ClientRectangle);
            var digits=At(new Point(Px(W-96),Px(Header+79)));
            var play=At(new Point(Px(W-150),Px(Header+79)));
            var reset=At(new Point(Px(W-42),Px(Header+79)));
            Checks.Check(digits!=null && digits.Tip==L.T("Изменить время") && play!=null && reset!=null && play!=digits,"three timer controls");
            SubmitTimer(digits.Click,"73",true);
            Checks.Check(Duration==4380 && DurationText(LeftSeconds())=="73:00","plain minutes over an hour");
            play.Click();
            SubmitTimer(digits.Click,"15:00",false);
            Checks.Check(running && Duration==4380,"cancel preserves active timer");
            SubmitTimer(digits.Click,"07:30",true);
            Checks.Check(!running && remaining==0 && Duration==450,"edit during timer");
            play.Click();
            reset.Click();
            Checks.Check(!running && LeftSeconds()==450,"reset button restores selection");
            SetDuration(1500);
            ToggleFocus();
            Checks.Check(running && LeftSeconds()>=1499,"timer start");
            ToggleFocus();
            Checks.Check(!running && remaining>0,"timer pause");
            ResetFocus();
            Checks.Check(!running && remaining==0,"timer reset");
            SetDuration(1);
            ToggleFocus();
            finishAt=clock.ElapsedMilliseconds-1;
            TickWidgets();
            Checks.Check(!running && timerCompleted && LeftSeconds()==0,"finished timer shows zero");
            ToggleFocus();
            Checks.Check(running && !timerCompleted && LeftSeconds()==1,"restart completed timer");
            finishAt=clock.ElapsedMilliseconds-1;
            ToggleFocus();
            Checks.Check(!running && timerCompleted && LeftSeconds()==0,"pause at deadline completes");
            ResetFocus();
            Checks.Check(!timerCompleted && LeftSeconds()==1,"reset clears completion");
            SetDuration(1500);
            prefs.Notes.Clear();
            prefs.Nick="earlier";
            Changed();
            SaveLater();
            prefs.Nick="latest";
            Changed();
            Flush();
            Checks.Check(Preferences.Load(file).Nick=="latest" && !dirty,"last change wins during background save");
            prefs.Nick="";
        }

        partial void AttachFixture(CoreWebView2 web)
        {
            web.AddWebResourceRequestedFilter("https://browse-tin.invalid/*", CoreWebView2WebResourceContext.All);
            web.AddWebResourceRequestedFilter("https://www.youtube.com/*",CoreWebView2WebResourceContext.All);
            web.AddWebResourceRequestedFilter("https://i.ytimg.com/*",CoreWebView2WebResourceContext.Image);
            web.WebResourceRequested += delegate(object sender, CoreWebView2WebResourceRequestedEventArgs e) {
                bool image=new Uri(e.Request.Uri).Host=="i.ytimg.com";
                var bytes=System.Text.Encoding.UTF8.GetBytes(image?
                    "<svg xmlns='http://www.w3.org/2000/svg' width='64' height='64'><rect width='64' height='64' fill='red'/></svg>":
                    "<!doctype html><title>Local test</title><h1>BrowseTIN</h1>");
                e.Response=web.Environment.CreateWebResourceResponse(new MemoryStream(bytes),200,"OK",
                    (image?"Content-Type: image/svg+xml":"Content-Type: text/html; charset=utf-8")+"\r\nCache-Control: no-store");
            };
        }

        async Task<string> TestThumbnail(CoreWebView2 web,string suffix)
        {
            await web.ExecuteScriptAsync("window.thumbResult='pending';var im=new Image();im.onload=()=>window.thumbResult='loaded';"+
                "im.onerror=()=>window.thumbResult='skipped';im.src='https://i.ytimg.com/"+suffix+".svg';document.body.appendChild(im);");
            var until=DateTime.UtcNow.AddSeconds(8);
            string result;
            do {
                result=await web.ExecuteScriptAsync("window.thumbResult");
                if (result!="\"pending\"") return result;
                await Task.Delay(25);
            } while(DateTime.UtcNow<until);
            return result;
        }

        internal void CheckLazySession()
        {
            int before=tabs.Count;
            var oldEngine=engine;
            prefs.RestoreSession=true;
            prefs.SessionTabs=new List<Link>{new Link("Saved","https://saved.example/"),new Link("Second","https://second.example/")};
            RestoreSessionTabs();
            var added=tabs.Skip(before).ToArray();
            Checks.Check(added.Length==2 && added.All(t=>t.Unloaded && t.Controller==null) && engine==oldEngine,"session restore allocates no engine or page");
            foreach(var tab in added) CloseTab(tab);
            ToggleRestoreSession(false);
            Checks.Check(prefs.SessionTabs.Count==0,"turn off session storage");
        }

        internal async Task<string> CheckPrivateEngine()
        {
            Checks.Check(privateSession && prefs.HttpsOnly && !prefs.KeepHistory,"private UI starts without history");
            Navigate("http://browse-tin.invalid/");
            var end=DateTime.UtcNow.AddSeconds(30);
            while((active.Controller==null || active.Busy) && active.Error=="" && DateTime.UtcNow<end) await Task.Delay(10);
            Checks.Check(active.Web!=null && active.Web.Profile.IsInPrivateModeEnabled,"actual WebView2 InPrivate profile "+active.Error);
            Checks.Check(active.Title=="Local test" && active.Url.StartsWith("https://") && prefs.History.Count==0,"HTTPS upgrade and private history");
            var before=active.Url;
            await active.Web.ExecuteScriptAsync("location.href='http://browse-tin.invalid/blocked';");
            await Task.Delay(500);
            Checks.Check(active.Web.Source==before && !active.Busy,"blocked insecure private navigation");
            prefs.Notes.Add(new Note{Body="private"});
            Changed(); Flush();
            Checks.Check(!File.Exists(file),"private preferences not written to disk");
            return "Private WebView2 profile: OK; HTTPS upgrade and blocked HTTP: OK; no BrowseTIN history or preferences saved.";
        }

        async Task CheckPlayer()
        {
            var site=active; var web=site.Web;
            // A local silent PCM stream exercises the actual HTMLMediaElement.
            // No remote requests, changes to system audio, or public playback.
            await web.ExecuteScriptAsync(@"(()=>{
                const n=240000,b=new ArrayBuffer(n+44),v=new DataView(b);
                function tag(k,s){for(let i=0;i<s.length;i++)v.setUint8(k+i,s.charCodeAt(i))}
                tag(0,'RIFF');v.setUint32(4,n+36,true);tag(8,'WAVEfmt ');v.setUint32(16,16,true);
                v.setUint16(20,1,true);v.setUint16(22,1,true);v.setUint32(24,8000,true);
                v.setUint32(28,8000,true);v.setUint16(32,1,true);v.setUint16(34,8,true);
                tag(36,'data');v.setUint32(40,n,true);new Uint8Array(b,44).fill(128);
                const a=document.createElement('audio');a.muted=true;a.id='fixture';a.controls=true;
                document.body.appendChild(a);a.src=URL.createObjectURL(new Blob([b],{type:'audio/wav'}));a.play();
            })()");
            for(int i=0;i<100 && await web.ExecuteScriptAsync("document.querySelector(\"audio\").readyState>1&&!document.querySelector(\"audio\").paused")!="true";i++)await Task.Delay(25);
            Checks.Check(await MediaAction(site,PlayerAction.Read) && site.HasElement && !site.Paused && site.MediaDuration>29,"media detected via tab command");
            site.Title="BrowseTIN   ·   Local video - YouTube";
            Size=new Size(Px(1280),Px(830));
            NewTab(null);
            Checks.Check(Player==site && active.Home && mediaClock.Enabled,"background player remains in title bar");
            StopMotion();CaptureWindow(this,"Media");
            var pause=At(new Point(Px(W-191-111),Px(21)));
            Checks.Check(pause!=null && pause.Tip==L.T("Пауза"),"player hit target");
            pause.Click();
            for(int i=0;i<60 && !site.Paused;i++)await Task.Delay(20);
            string pausedResult=await web.ExecuteScriptAsync("document.querySelector('audio').paused");
            Console.WriteLine("Pause UI {0} site {1} clock {2} pending {3} suspended {4} order {5}",site.Paused,pausedResult,mediaClock.Enabled,site.MediaPending,site.Sleeping,site.MediaOrder);
            Checks.Check(site.Paused && !mediaClock.Enabled && pausedResult=="true","pause background media");
            Checks.Check(await MediaAction(site,PlayerAction.Forward) && site.MediaPosition>=10,"seek forward");
            Checks.Check(await MediaAction(site,PlayerAction.Back) && site.MediaPosition<8,"seek backward");
            prefs.SeekInterval=15;
            Checks.Check(await MediaAction(site,PlayerAction.Forward) && site.MediaPosition>=15 && site.MediaPosition<21,"configured step");
            Checks.Check(await MediaAction(site,PlayerAction.Volume,3800) && Math.Abs(site.ElementVolume-.38)<.002,"element volume");
            Checks.Check(await MediaAction(site,PlayerAction.Seek,5000) && Math.Abs(site.MediaPosition-site.MediaDuration/2)<.4,"seek percentage");
            Checks.Check(await MediaAction(site,PlayerAction.Volume,10500) && site.ElementVolume==1,"volume clamp");
            var deckHit=At(new Point(Px(PlayerLeft+18),Px(21)));
            Checks.Check(deckHit!=null && deckHit.Tip==L.T("Медиапанель во вкладках"),"deck control");
            deckHit.Click();
            for(int i=0;i<60 && site.MediaPending;i++)await Task.Delay(20);
            var sliders=deck;
            Checks.Check(sliders!=null && sliders.Visible && sliders.Menu.Visible && active.Home,"open HTML5 media controls");
            using(var snap=new Bitmap(sliders.Width,sliders.Height))
            {
                sliders.DrawToBitmap(snap,sliders.ClientRectangle);
                snap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Deck.png"));
            }
            Action<int,int> setSlider=(x,y)=>{
                var pt=new IntPtr((Px(y)<<16)|Px(x));
                SendMessage(sliders.Handle,0x201,new IntPtr(1),pt);
                SendMessage(sliders.Handle,0x202,IntPtr.Zero,pt);
            };
            setSlider(134,114);
            for(int i=0;i<60 && site.MediaPending;i++)await Task.Delay(20);
            Checks.Check(deck==sliders && sliders.Visible && Math.Abs(site.ElementVolume-.38)<.01,"deck volume via mouse");
            setSlider(95,64);
            for(int i=0;i<60 && site.MediaPending;i++)await Task.Delay(20);
            Checks.Check(Math.Abs(site.MediaPosition-site.MediaDuration*.25)<.4,"deck seek via mouse");
            sliders.Menu.Close();
            Checks.Check(deck==null && active.Home,"deck cleanup");
            prefs.SeekInterval=10;
            ToggleMute(site);
            for(int i=0;i<50 && !site.Muted;i++)await Task.Delay(20);
            Checks.Check(site.Muted,"mute background tab");ToggleMute(site);
            Checks.Check(await MediaAction(site,PlayerAction.Play) && !site.Paused,"resume background media");
            Size=new Size(Px(680),Px(530));
            CaptureWindow(this,"MediaCompact");
            Checks.Check(At(new Point(Px(PlayerLeft+40),Px(21))).Tip==site.Title,"compact media title");
            var close=At(new Point(Px(W-191-18),Px(21)));
            close.Click();
            Checks.Check(Player==null && !mediaClock.Enabled,"close player stops timer");
            await web.ExecuteScriptAsync("document.querySelector('audio').pause();document.querySelector('audio').remove()");
            CloseTab(active);
            Checks.Check(active==site,"return to media tab");
            Checks.Check(!await MediaAction(site,PlayerAction.Read) && Player==null,"no player after media removal");
        }

        internal async Task<string> CheckEngine()
        {
            Navigate("https://browse-tin.invalid/cancel");
            if(active.Busy && active.Controller==null)
            {
                int prior=active.InitEpoch;
                StopLoading();
                Checks.Check(!active.Busy && active.Controller==null && active.InitEpoch>prior,"cancel controller initialization");
            }
            var timer=Stopwatch.StartNew();
            Navigate("https://browse-tin.invalid/");
            var end=DateTime.UtcNow.AddSeconds(32);
            while(active.Controller==null && active.Error=="" && DateTime.UtcNow<end) await Task.Delay(5);
            Checks.Check(active.Web!=null,"WebView2 controller: "+active.Error);
            while ((active.Busy || active.Title!="Local test") && DateTime.UtcNow<end)
                await Task.Delay(5);
            Checks.Check(active.Title=="Local test" && !active.Busy,"engine renders local HTML");
            Checks.Check(prefs.History.Count==1,"successful navigation in history");
            long cold=timer.ElapsedMilliseconds;
            var reclaimed=await CollectPageHeap(active.Web);
            Checks.Check(reclaimed.Length==2 && reclaimed[0]>0 && reclaimed[1]>0,"real renderer JS heap collection and measurement");
            var first = active;
            if (!first.MemoryTargetUnavailable)
            {
                Checks.Check(first.MemoryTargetLow==false,"normal target on active page");
                prefs.LowMemoryActive=true;
                UpdateMemoryTargets();
                Checks.Check(first.MemoryTargetLow==true,"opt-in low usage requested");
                prefs.LowMemoryActive=false;
                UpdateMemoryTargets();
                Checks.Check(first.MemoryTargetLow==false,"restore normal usage");
            }
            NewTab(null);
            Checks.Check(!first.Controller.IsVisible && active.Home,"hide web tab");
            if (!first.MemoryTargetUnavailable)
                Checks.Check(first.MemoryTargetLow==true,"background low memory target");
            ActivateTab(first);
            Checks.Check(first.Controller.IsVisible && address.Text==first.Url,"reselect tab");
            if (!first.MemoryTargetUnavailable)
                Checks.Check(first.MemoryTargetLow==false,"foreground restores normal target");
            NewTab(null);
            string oldUrl=first.Url;
            Checks.Check(UnloadTabCore(first) && first.Controller==null && first.Unloaded && first.Url==oldUrl,"real controller released while retaining tab");
            ActivateTab(first);
            var wakeLimit=DateTime.UtcNow.AddSeconds(20);
            while((first.Controller==null || first.Busy) && DateTime.UtcNow<wakeLimit) await Task.Delay(10);
            Checks.Check(first.Web!=null && !first.Busy && !first.Unloaded && first.Url==oldUrl,"unloaded tab restores by navigation");
            NewTab(null);
            reserve=CreateSurface();
            var ready=await reserve;
            Checks.Check(!ready.IsVisible,"hidden reserve");
            var profile=await GetProfile();
            string folder=Path.Combine(root,"sample");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"manifest.json"),
                "{\"manifest_version\":3,\"name\":\"BrowseTIN local fixture\",\"version\":\"1.0\","+
                "\"content_scripts\":[{\"matches\":[\"https://browse-tin.invalid/*\"],\"css\":[\"sample.css\"],\"run_at\":\"document_start\"}]}");
            File.WriteAllText(Path.Combine(folder,"sample.css"),"h1{color:rgb(17, 23, 37)!important}");
            string localCopy=ExtensionStore.Snapshot(folder,root);
            var ext=await profile.AddBrowserExtensionAsync(localCopy);
            File.WriteAllText(Path.Combine(folder,"sample.css"),"h1{color:red!important}");
            Checks.Check(File.ReadAllText(Path.Combine(localCopy,"sample.css")).Contains("17, 23, 37"),"installed copy unchanged after source update");
            Checks.Check((await profile.GetBrowserExtensionsAsync()).Any(item=>item.Id==ext.Id),"extension list");
            timer.Restart();
            Navigate("https://browse-tin.invalid/warm");
            Checks.Check(reserve==null && active.Controller==ready,"reserve transferred");
            while ((active.Busy || active.Title!="Local test") && timer.ElapsedMilliseconds<15000) await Task.Delay(5);
            Checks.Check(active.Title=="Local test" && !active.Busy,"warm page");
            long warm=timer.ElapsedMilliseconds;
            string color=await active.Web.ExecuteScriptAsync("getComputedStyle(document.querySelector('h1')).color");
            await ext.EnableAsync(false);
            Checks.Check(!ext.IsEnabled,"disable extension");
            await ext.EnableAsync(true);
            await ext.RemoveAsync();
            Checks.Check(!(await profile.GetBrowserExtensionsAsync()).Any(item=>item.Id==ext.Id),"remove extension");
            Checks.Check(color.Contains("17, 23, 37"),"extension applied: "+color);
            Navigate("https://www.youtube.com/watch?v=browsetin-local-fixture");
            FocusAddress();
            address.Text="editing while navigating";
            var until=DateTime.UtcNow.AddSeconds(15);
            while ((active.Busy || active.Title!="Local test") && DateTime.UtcNow<until) await Task.Delay(10);
            Checks.Check(!active.Busy && active.Title=="Local test","synthetic watch page rendered");
            Checks.Check(address.Focused && address.Text=="editing while navigating","draft and address focus survive navigation completion");
            FocusPage();
            foreach(var kind in new[]{"vi","vi_webp","an_webp","sb"})
                Checks.Check(await TestThumbnail(active.Web,kind+"/test/frame")=="\"loaded\"","watch image loads: "+kind);
            await CheckPlayer();
            prefs.PrepareNextPage=true;
            NewTab(null);
            Checks.Check(reserve!=null,"explicit preparation with sites open");
            await reserve;
            var websites=tabs.Where(tab=>tab.Web!=null).ToArray();
            int beforeUnload=engine.Result.GetProcessInfos().Count;
            Checks.Check(websites.All(UnloadTabCore) && websites.All(t=>t.Controller==null && t.Unloaded),"unload all inactive website controllers");
            Checks.Check(reserve==null && active.Home,"release spare with last website");
            await Task.Delay(1500);
            int processes;
            try { processes=engine.Result.GetProcessInfos().Count; }
            catch (Exception) { processes=-1; }
            return "WebView2   •   OK\r\nLocal HTML, cold: "+cold+" ms\r\nLocal HTML, preloaded: "+warm+
                " ms\r\nMV3 CSS: "+color+"\r\nInstall, list, disable, enable, remove: OK\r\nWeb processes before and after unloading sites: "+beforeUnload+" -> "+processes;
        }
    }
}
