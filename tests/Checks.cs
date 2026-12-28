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
            const string watch="https://www.youtube.com/watch?v=sample";
            var image=CoreWebView2WebResourceContext.Image;
            Check(Browser.SkipVideoThumbnail(watch,"https://i.ytimg.com/vi/sample/hqdefault.jpg",image),"watch thumbnail skipped");
            Check(Browser.SkipVideoThumbnail(watch,"https://i.ytimg.com/an_webp/sample/default.webp",image),"animated thumbnail skipped");
            Check(!Browser.SkipVideoThumbnail("https://www.youtube.com/","https://i.ytimg.com/vi/sample/hqdefault.jpg",image),"homepage thumbnails preserved");
            Check(!Browser.SkipVideoThumbnail("https://www.youtube.com.evil.test/watch","https://i.ytimg.com/vi/sample/hqdefault.jpg",image),"other sites preserved");
            Check(!Browser.SkipVideoThumbnail(watch,"https://i.ytimg.com.evil.test/vi/sample/hqdefault.jpg",image),"other hosts preserved");
            Check(!Browser.SkipVideoThumbnail(watch,"https://r1.googlevideo.com/videoplayback",CoreWebView2WebResourceContext.Media),"video preserved");
            Check(!Browser.SkipVideoThumbnail(watch,"https://i.ytimg.com/vi/sample/hqdefault.jpg",CoreWebView2WebResourceContext.Media),"non-image requests preserved");
            Check(!Browser.SkipVideoThumbnail(watch,"https://i.ytimg.com/sb/sample/storyboard.jpg",image),"seek previews preserved");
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
            File.WriteAllText(file,"{\"Engine\":\"Google\",\"KeepHistory\":true}");
            p=Preferences.Load(file);
            Check(p.Animate && p.SleepSeconds==60 && !p.CustomImage && !p.LowMemoryActive && !p.LightVideo,"compatible preferences");
            p.SleepSeconds=15;p.Animate=false;p.LowMemoryActive=true;p.LightVideo=true;
            p.Save(file);
            p=Preferences.Load(file);
            Check(p.SleepSeconds==15 && !p.Animate && p.LowMemoryActive && p.LightVideo,"remember performance settings");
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
            Check(draft.Contains("title=Topic%20%26%20test") && draft.Contains("version=BrowseTIN%200.3.2beta2") && draft.Contains("steps=Step%201") && draft.Contains("result=Result"),"pre-filled bug form");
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
            bool engine = args.Length==1 && args[0]=="--engine";
            try
            {
                TestModel(dir);
                TestUpgrade(dir);
                using(var browser = new Browser(dir,true))
                {
                    browser.StartPosition=FormStartPosition.Manual;
                    browser.WindowState=FormWindowState.Normal;
                    browser.ShowInTaskbar=false;
                    browser.Location=new Point(-12000,-12000);
                    browser.Shown += async delegate {
                        try
                        {
                            await Task.Yield();
                            browser.CheckLayout(watch);
                            await browser.CheckInteractions();
                            await browser.CheckStudio();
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
                if (!engine && Directory.Exists(dir)) Directory.Delete(dir,true);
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
            StartGreeting();
            Checks.Check(greetingAt>=0 && GreetingPhase()<1,"greeting starts on Home");
            await Task.Delay(1600);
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
            Checks.Check(!motion.Enabled,"reduced motion");
            prefs.Animate=true;
            systemMotion=false;
            Checks.Check(!MotionAllowed,"default respects reduced motion");
            SetMotion(true);
            Checks.Check(Animated && prefs.AllowMotionOverride,"explicit application animation opt in");
            SetMotion(false);
            Checks.Check(!Animated && !prefs.AllowMotionOverride,"remove motion override");
            prefs.Animate=true;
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
                    if (section==Section.Home || section==Section.Feedback || section==Section.Welcome || section==Section.General || section==Section.Notes || section==Section.About || section==Section.Import)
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
                    foreach(Section choice in new[]{Section.Welcome,Section.Home,Section.Speed,Section.Privacy,Section.General})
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
                "im.onerror=()=>window.thumbResult='skipped';im.src='https://i.ytimg.com/vi/test/"+suffix+".svg';document.body.appendChild(im);");
            var until=DateTime.UtcNow.AddSeconds(8);
            string result;
            do {
                result=await web.ExecuteScriptAsync("window.thumbResult");
                if (result!="\"pending\"") return result;
                await Task.Delay(25);
            } while(DateTime.UtcNow<until);
            return result;
        }

        internal async Task<string> CheckEngine()
        {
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
            var ext=await profile.AddBrowserExtensionAsync(folder);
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
            var until=DateTime.UtcNow.AddSeconds(15);
            while ((active.Busy || active.Title!="Local test") && DateTime.UtcNow<until) await Task.Delay(10);
            Checks.Check(!active.Busy && active.Title=="Local test","synthetic watch page rendered");
            prefs.LightVideo=false;
            Checks.Check(await TestThumbnail(active.Web,"normal")=="\"loaded\"","normal thumbnail actually loads");
            prefs.LightVideo=true;
            Checks.Check(await TestThumbnail(active.Web,"light")=="\"skipped\"","light thumbnail actually skipped");
            Checks.Check(active.SkippedThumbnails==1,"real skipped thumbnail counter");
            prefs.LightVideo=false;
            Checks.Check(await TestThumbnail(active.Web,"restored")=="\"loaded\"","thumbnail restored");
            prefs.PrepareNextPage=true;
            NewTab(null);
            Checks.Check(reserve!=null,"explicit preparation with sites open");
            await reserve;
            foreach(var live in tabs.Where(tab=>tab.Web!=null).ToArray()) CloseTab(live);
            Checks.Check(reserve==null && active.Home,"release spare with last website");
            await Task.Delay(1500);
            int processes;
            try { processes=engine.Result.GetProcessInfos().Count; }
            catch (Exception) { processes=-1; }
            return "WebView2   •   OK\r\nLocal HTML, cold: "+cold+" ms\r\nLocal HTML, preloaded: "+warm+
                " ms\r\nMV3 CSS: "+color+"\r\nInstall, list, disable, enable, remove: OK\r\nWeb processes after closing sites: "+processes;
        }
    }
}
