using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace BrowseTIN
{
    internal sealed class Tab
    {
        public string Title = L.T("Новая вкладка"), Url = "", Pending = "", Error = "";
        public bool Busy, Sleeping, Suspending, Playing, Muted, Unloaded;
        public bool? MemoryTargetLow;
        public bool MemoryTargetUnavailable;
        public DateTime HiddenAt;
        public DateTime RetryAt;
        public int Transfers;
        public bool CollectingHeap;
        public string Draft = "";
        public bool BackAvailable, ForwardAvailable;
        public ulong Navigation;
        public int InitEpoch, MediaGeneration;
        public long MediaOrder,MediaAt;
        public bool Paused,HasElement,MediaPending;
        public double MediaPosition,MediaDuration,MediaRate,ElementVolume;
        public CoreWebView2Controller Controller;
        public CoreWebView2 Web { get { return Controller == null ? null : Controller.CoreWebView2; } }
        public bool Home { get { return Url == ""; } }
    }

    internal sealed partial class Browser : Form
    {
        readonly List<Tab> tabs = new List<Tab>();
        readonly List<string> closed = new List<string>();
        readonly string root, file;
        readonly Preferences prefs;
        readonly Timer sleeper = new Timer { Interval = 15000 };
        readonly Timer saveTimer = new Timer { Interval = 700 };
        Task<CoreWebView2Environment> engine;
        static bool loaderReady;
        Tab active;
        bool closing, dirty, readOnly;
        Task pendingSave;
        int firstTab;

        readonly bool testing, privateSession;
        readonly string sessionProxy;
        internal Browser(string profile,bool testMode=false,bool privateMode=false,Preferences normalSettings=null)
        {
            testing=testMode;
            privateSession=privateMode;
            root = profile;
            file = Path.Combine(root, "preferences.json");
            try { prefs = privateSession ? PrivateSettings(normalSettings) : Preferences.Load(file); }
            catch (Exception)
            {
                prefs = new Preferences();
                readOnly = true;
            }
            sessionProxy=prefs.ProxyEndpoint;
            L.Use(prefs.Locale);
            Art.SetTheme(prefs.AccentColor,prefs.SurfaceColor);
            pinsFolded=prefs.Folded;
            SetupWindow();
            mediaClock.Tick+=delegate {TickPlayer();};
            pinClock.Tick+=delegate{RefreshPins();PlanPins();};
            widgetTick.Tick+=delegate { TickWidgets(); };
            saveTimer.Tick += delegate { SaveLater(); };
            sleeper.Tick += delegate { SleepHidden(); };
            NewTab(null);
            RestoreSessionTabs();
            Shown += delegate {
                PlanPins();
                search.Focus();
                if (active.Home)
                {
                    Ignite();
                    if (prefs.Welcomed || readOnly) {StartGreeting();StartLaunch();}
                }
                if (!testing)
                {
                    ScheduleWidgets();
                    if (!readOnly && !prefs.Welcomed)
                    {
                        Changed();
                        Flush();
                        Later(delegate { StudioPage(Section.Welcome); });
                    }
                }
                if (readOnly) Notice(L.T("Не удалось прочитать настройки. Старый файл сохранён, изменения временные."));
            };
        }

        internal static Preferences PrivateSettings(Preferences settings)
        {
            var source=settings??new Preferences();
            return new Preferences {
                Locale=source.Locale, Engine=source.Engine, ProxyEndpoint=source.ProxyEndpoint,
                DarkSites=source.DarkSites, DefaultZoom=source.DefaultZoom,
                Wallpaper=source.Wallpaper==3?1:source.Wallpaper,LiveSky=source.LiveSky,DimWallpaper=source.DimWallpaper,LaunchMotion=source.LaunchMotion,
                SeekInterval=source.SeekInterval,HidePlayer=source.HidePlayer,QuietWidgets=source.QuietWidgets,
                AccentColor="#B89AFF", SurfaceColor="#21103A", Welcomed=true,
                KeepHistory=false, HttpsOnly=true, StrictTracking=true, BlockSensitivePermissions=true,
                Greet=false, PrepareNextPage=false, SaveMemory=source.SaveMemory
            };
        }

        string TitleSuffix { get { return privateSession?"  -  BrowseTIN  /  "+L.T("Приватный режим"):"  -  BrowseTIN"; } }
        string HomeTitle { get { return privateSession?L.T("Приватная вкладка"):L.T("Новая вкладка"); } }

        void OpenPrivate()
        {
            if(privateSession) { NewTab(null); return; }
            Flush();
            if(dirty) { Notice(L.T("Не удалось прочитать сетевые настройки. Приватное окно не открыто.")); return; }
            // The preview window has a separate preferences file and single-instance mutex.
            bool preview=Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar))=="BrowseTIN-Preview-r7";
            try { System.Diagnostics.Process.Start(Application.ExecutablePath,preview?"--private --preview":"--private"); }
            catch(Exception) { Notice(L.T("Не удалось открыть приватное окно.")); }
        }

        // Store only explicitly opted-in page URLs and titles. No form data,
        // cookies or page state. Restored pages allocate no controller until selected.
        void RestoreSessionTabs()
        {
            if(privateSession || !prefs.RestoreSession || prefs.SessionTabs==null) return;
            foreach(var link in prefs.SessionTabs.Where(l=>Address.IsWeb(l.Url)).Take(40))
                tabs.Add(new Tab{Url=link.Url,Pending=link.Url,Title=PageTitle(link.Name,link.Url),Unloaded=true});
            RefreshHeader();
        }

        void CaptureSession()
        {
            if(privateSession || !prefs.RestoreSession) return;
            prefs.SessionTabs=tabs.Where(t=>Address.IsWeb(t.Url)).Take(40)
                .Select(t=>new Link(PageTitle(t.Title,t.Url),t.Url)).ToList();
            dirty=true;
        }

        void SessionChanged()
        {
            if(!privateSession && prefs.RestoreSession)
            {
                CaptureSession();
                Changed(true);
            }
        }

        void ToggleRestoreSession(bool value)
        {
            if(privateSession) return;
            prefs.RestoreSession=value;
            if(value) CaptureSession();
            else prefs.SessionTabs.Clear();
            Changed();
        }

        void Changed(bool headerOnly=false)
        {
            if(privateSession) { if(headerOnly) RefreshHeader(); else Invalidate(); return; }
            dirty = true;
            saveTimer.Stop();
            saveTimer.Start();
            if (headerOnly) RefreshHeader(); else Invalidate();
        }

        async void SaveLater()
        {
            saveTimer.Stop();
            if (!dirty || readOnly || closing || privateSession) return;
            if (pendingSave!=null) { saveTimer.Start(); return; }
            var snapshot=prefs.Snapshot();
            dirty=false;
            var current=pendingSave=Task.Run(()=>snapshot.Save(file));
            try { await current; }
            catch
            {
                if (pendingSave==current && !closing)
                {
                    dirty=true;
                    Notice(L.T("Не удалось сохранить настройки на диске."));
                }
            }
            finally { if (pendingSave==current) pendingSave=null; }
        }

        void Flush()
        {
            saveTimer.Stop();
            if (pendingSave!=null)
            {
                try { pendingSave.GetAwaiter().GetResult(); }
                catch { dirty=true; }
                pendingSave=null;
            }
            if (!dirty || readOnly || privateSession) return;
            try { prefs.Save(file); dirty = false; }
            catch (Exception) { if (!closing) Notice(L.T("Не удалось сохранить настройки на диске.")); }
        }

        void NewTab(string url)
        {
            var tab = new Tab {Title=HomeTitle,Pending=url??""};
            tabs.Add(tab);
            ActivateTab(tab);
            if (Address.IsWeb(url)) Navigate(url);
        }

        void ActivateTab(Tab t)
        {
            if (!tabs.Contains(t)) return;
            if (active==t) { FocusPage(); return; }
            if (active != null && active != t)
            {
                if (active.Home) active.Draft=search.Text;
                active.HiddenAt = DateTime.UtcNow;
                active.RetryAt = DateTime.MinValue;
                if (active.Controller != null) active.Controller.IsVisible = false;
            }
            active = t;
            if (t.Controller != null)
            {
                Wake(t);
                t.Controller.Bounds = ViewBounds;
                t.Controller.IsVisible = !Minimized;
            }
            search.Text=t.Draft;
            search.SelectionStart=search.TextLength;
            RefreshPage();
            if (t.Unloaded)
            {
                t.Unloaded=false;
                Navigate(t.Url);
                return;
            }
            FocusPage();
            UpdateTimer();
            if (Visible)
            {
                TabTransition(t);
                ScheduleWidgets();
                if (t.Home && !Address.IsWeb(t.Pending)) Warm();
            }
        }

        void FocusPage()
        {
            if (active.Home) search.Focus();
            else if (active.Controller != null)
                active.Controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
            else Focus();
        }

        void RefreshPage()
        {
            DismissFinder(false);
            tips.SetToolTip(this,"");
            Cursor=Cursors.Default;
            SetAddress(active.Url);
            Text = active.Title + TitleSuffix;
            LayoutPage();
            Invalidate();
        }

        bool Minimized { get { return WindowState==FormWindowState.Minimized; } }
        Tab VisibleTab { get { return Minimized ? null : active; } }

        // WebView2's memory target is a best-effort hint, not a physical RAM limit.
        // Never initialize an engine for this hint. Background media/downloads stay normal.
        internal static bool ShouldLowerMemoryTarget(Tab t,Tab visible,bool saveMemory,bool activeLow)
        {
            if (t.Busy || t.Transfers>0) return false;
            if (t==visible) return activeLow;
            return saveMemory && !t.Playing;
        }

        void UpdateMemoryTargets()
        {
            if (closing) return;
            foreach (var t in tabs)
            {
                if (t.Controller==null || t.MemoryTargetUnavailable) continue;
                bool low=ShouldLowerMemoryTarget(t,VisibleTab,prefs.SaveMemory,prefs.LowMemoryActive);
                if (t.MemoryTargetLow.HasValue && t.MemoryTargetLow.Value==low) continue;
                try
                {
                    t.Web.MemoryUsageTargetLevel=low?CoreWebView2MemoryUsageTargetLevel.Low:
                        CoreWebView2MemoryUsageTargetLevel.Normal;
                    t.MemoryTargetLow=low;
                }
                catch (Exception) { t.MemoryTargetUnavailable=true; }
            }
        }

        void ToggleActiveMemoryTarget()
        {
            prefs.LowMemoryActive=!prefs.LowMemoryActive;
            UpdateMemoryTargets();
            Changed();
            Notice(prefs.LowMemoryActive?L.T("Запрошена экономия памяти активной вкладки. Возможны задержки."):
                L.T("Обычный режим памяти активной вкладки."));
        }

        // Schedule the earliest eligible tab, with no fixed polling interval.
        void UpdateTimer()
        {
            sleeper.Stop();
            if (closing) return;
            UpdateMemoryTargets();
            if (!prefs.SaveMemory) return;
            var next=DateTime.MaxValue;
            foreach (var t in tabs)
            {
                if (t.Controller==null || !CanSleep(t,VisibleTab)) continue;
                DateTime when=t.HiddenAt.AddSeconds(prefs.SleepSeconds);
                if (when<t.RetryAt) when=t.RetryAt;
                if (when<next) next=when;
            }
            if (next==DateTime.MaxValue) return;
            sleeper.Interval=(int)Math.Max(40,Math.Min(300000,Math.Ceiling((next-DateTime.UtcNow).TotalMilliseconds)));
            sleeper.Start();
        }

        void Wake(Tab t)
        {
            if (t.Controller != null && (t.Sleeping || t.Suspending))
            {
                t.Web.Resume();
                t.Sleeping = false;
            }
        }

        static bool CanSleep(Tab t,Tab selected)
        {
            return t!=selected && !t.Busy && !t.Playing && !t.Sleeping && !t.Suspending && t.Transfers==0;
        }

        internal static bool ReadyToSleep(Tab t, Tab selected, DateTime now, int wait=60)
        {
            return CanSleep(t,selected) && now>=t.RetryAt && (now-t.HiddenAt).TotalSeconds>=wait;
        }

        async void SleepHidden(bool immediate=false)
        {
            sleeper.Stop();
            foreach (var t in tabs.ToArray())
            {
                if (closing || !prefs.SaveMemory) return;
                if (t.Controller==null || !CanSleep(t,VisibleTab)) continue;
                if (!immediate && !ReadyToSleep(t,VisibleTab,DateTime.UtcNow,prefs.SleepSeconds)) continue;
                t.Suspending = true;
                try
                {
                    bool slept = await t.Web.TrySuspendAsync();
                    if (closing) return;
                    if (t.Controller != null)
                    {
                        t.Sleeping = slept;
                        if (VisibleTab == t || !prefs.SaveMemory || t.Playing || t.Transfers>0 || t.Busy) Wake(t);
                    }
                }
                catch (Exception) { t.Sleeping = false; } // Suspension is an optional optimization.
                finally
                {
                    t.Suspending = false;
                    if (!t.Sleeping) t.RetryAt=DateTime.UtcNow.AddSeconds(60);
                }
            }
            if (!closing)
            {
                UpdateTimer();
                RefreshHeader();
                RefreshFooter();
                if (immediate) Notice(L.T("Спящих вкладок  ·  ")+tabs.Count(t=>t.Sleeping));
            }
        }

        internal static bool CanUnload(Tab t,Tab selected)
        {
            return t!=selected && !t.Home && !t.Unloaded && !t.Busy && !t.Playing &&
                !t.Suspending && t.Transfers==0 && t.Error.Length==0;
        }

        bool UnloadTabCore(Tab t)
        {
            if (!tabs.Contains(t) || t.Controller==null || !CanUnload(t,active)) return false;
            Release(t);
            PlanPlayer();
            t.Unloaded=true;
            t.BackAvailable=t.ForwardAvailable=false;
            ReleaseUnusedSurface();
            return true;
        }

        void UnloadTabs(Tab single=null)
        {
            var candidates=(single==null?tabs.ToArray():new[]{single})
                .Where(t=>t.Controller!=null && CanUnload(t,active)).ToArray();
            if(candidates.Length==0) return;
            if(MessageBox.Show(this,String.Format(L.T("Выгрузить вкладки ({0})? Страницы откроются заново; несохранённые формы и позиция могут потеряться. Аудио и загрузки не затрагиваются."),candidates.Length),
                "BrowseTIN",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes) return;
            int count=candidates.Count(UnloadTabCore);
            UpdateTimer();
            RefreshHeader(); RefreshFooter();
            Notice(String.Format(L.T("Выгружено вкладок: {0}"),count));
        }

        void ToggleSaving()
        {
            prefs.SaveMemory = !prefs.SaveMemory;
            if (!prefs.SaveMemory) foreach (var t in tabs) Wake(t);
            UpdateTimer();
            Changed();
            RefreshFooter();
            Notice(prefs.SaveMemory ? L.T("Сон фоновых вкладок через ")+DelayName(prefs.SleepSeconds) :
                L.T("Экономия памяти выключена."));
        }

        void CloseTab(Tab t)
        {
            int i = tabs.IndexOf(t);
            if (i < 0) return;
            if (tabs.Count == 1) { Close(); return; }
            if(t.Transfers>0 && !testing && MessageBox.Show(this,L.T("Вкладка ещё скачивает файлы. Закрыть и прервать загрузки?"),
                "BrowseTIN",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes) return;
            if (!t.Home)
            {
                closed.Add(t.Url);
                if (closed.Count > 20) closed.RemoveAt(0);
            }
            tabs.RemoveAt(i);
            SessionChanged();
            Release(t);
            PlanPlayer();
            ReleaseUnusedSurface();
            if (active == t) ActivateTab(tabs[Math.Min(i, tabs.Count - 1)]);
            else { UpdateTimer(); RefreshHeader(); RefreshFooter(); RefreshPins(); }
        }

        void UndoClose()
        {
            if (closed.Count == 0) return;
            string url = closed.Last();
            closed.RemoveAt(closed.Count - 1);
            NewTab(url);
        }

        static void Release(Tab t)
        {
            ClearMedia(t);
            t.InitEpoch++;
            var c = t.Controller;
            t.Controller = null;
            if (c != null) try { c.Close(); } catch (Exception) { } // Process may already have failed.
            t.Sleeping = t.Playing = t.Muted = t.Busy = false;
            t.Transfers=0;
            t.BackAvailable=t.ForwardAvailable=false;
            t.MemoryTargetLow=null;
            t.MemoryTargetUnavailable=false;
        }

        void GoHome()
        {
            if (!active.Home) NewTab(null);
            else search.Focus();
        }

        void Submit(string text)
        {
            string url = Address.Resolve(text, prefs.Engine, true);
            if (url != null) Navigate(url);
            else if (!String.IsNullOrWhiteSpace(text)) Notice(L.T("Введите поисковый запрос или адрес HTTP(S)."));
        }

        static void PrepareLoader()
        {
            // The native DLL path must be set BEFORE any environment API, including
            // the version query in About and Extensions. This does not start a browser process.
            if (loaderReady) return;
            CoreWebView2Environment.SetLoaderDllFolderPath(AppDomain.CurrentDomain.BaseDirectory);
            loaderReady = true;
        }

        Task<CoreWebView2Environment> GetEngine()
        {
            if (engine == null || engine.IsFaulted || engine.IsCanceled)
            {
                PrepareLoader();
                engine = CoreWebView2Environment.CreateAsync(null, Path.Combine(root,"WebView2"),
                    new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled=!privateSession,
                        AdditionalBrowserArguments=NetworkPrivacy.BrowserArguments(sessionProxy) });
            }
            return engine;
        }

        async void Navigate(string url)
        {
            if (!Address.IsWeb(url)) return;
            if(prefs.HttpsOnly) url=NetworkPrivacy.Upgrade(url);
            var t = active;
            bool initializing = t.Busy && t.Controller == null;
            int attempt=t.InitEpoch;
            if(!initializing && t.Controller==null) attempt=++t.InitEpoch;
            t.Unloaded=false;
            t.Pending = url;
            t.Url = url;
            t.Title = new Uri(url).Host;
            t.Error = "";
            t.Busy = true;
            t.Draft="";
            SessionChanged();
            ScheduleWidgets();
            StartLoading();
            RefreshPage();
            UpdateMemoryTargets();
            Focus();
            if (initializing) return;
            try
            {
                if (t.Controller == null)
                {
                    var pending=reserve;
                    reserve=null;
                    var controller = await (pending??CreateSurface());
                    if (closing || !tabs.Contains(t) || t.InitEpoch!=attempt) { controller.Close(); return; }
                    t.Controller = controller;
                    controller.ZoomFactor=prefs.DefaultZoom/100.0;
                    controller.IsVisible = t == VisibleTab;
                    controller.Bounds = ViewBounds;
                    controller.DefaultBackgroundColor = Color.Black;
                    controller.AllowExternalDrop = false;
                    Wire(t);
                    UpdateTimer();
                }
                t.Web.Navigate(t.Pending);
                if (t == active && !addressEdited) FocusPage();
            }
            catch (Exception ex)
            {
                if (closing || !tabs.Contains(t) || t.InitEpoch!=attempt) return;
                if (testing) Console.Error.WriteLine(ex.ToString());
                if (t.Controller == null) engine = null;
                FailTab(t, L.T("WebView2 не запустился. Проверьте установку Runtime и доступ к профилю.  •  ") +
                    ex.HResult.ToString("X8"));
            }
        }

        void FailTab(Tab t, string error)
        {
            Release(t);
            PlanPlayer();
            ReleaseUnusedSurface();
            UpdateTimer();
            t.Error = error;
            t.Title = L.T("Не удалось открыть страницу");
            if (active == t) RefreshPage();
            else Invalidate();
        }

        void Later(Action action)
        {
            if (!closing && IsHandleCreated) BeginInvoke(new Action(delegate { if (!closing) action(); }));
        }

        partial void AttachFixture(CoreWebView2 web);

        void Wire(Tab t)
        {
            var w = t.Web;
            AttachFixture(w);
            w.Settings.AreHostObjectsAllowed = false;
            w.Settings.IsWebMessageEnabled = false;
            w.Settings.IsPasswordAutosaveEnabled = false;
            w.Settings.IsGeneralAutofillEnabled = false;
            w.Settings.IsBuiltInErrorPageEnabled = true;
            Tune(w.Profile);
            w.PermissionRequested += delegate(object sender, CoreWebView2PermissionRequestedEventArgs e) {
                if (!prefs.BlockSensitivePermissions) return;
                switch(e.PermissionKind)
                {
                    case CoreWebView2PermissionKind.Camera:
                    case CoreWebView2PermissionKind.Microphone:
                    case CoreWebView2PermissionKind.Geolocation:
                    case CoreWebView2PermissionKind.ClipboardRead:
                        e.SavesInProfile=false;
                        e.State=CoreWebView2PermissionState.Deny;
                        break;
                }
            };

            w.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e) {
                if (!Address.IsWeb(e.Uri)) { e.Cancel = true; return; }
                if(prefs.HttpsOnly && NetworkPrivacy.InsecureRemote(e.Uri))
                {
                    e.Cancel=true;
                    t.Busy=false;
                    if(t==active) Notice(L.T("HTTP заблокирован режимом HTTPS. Используйте HTTPS или измените настройку."));
                    UpdateTimer(); RefreshHeader();
                    return;
                }
                ClearMedia(t);PlanPlayer();
                t.Navigation=e.NavigationId;
                t.Busy = true;
                t.Pending = e.Uri;
                if (active == t) { SyncAddress(e.Uri); StartLoading(); }
                UpdateMemoryTargets();
                RefreshHeader();
            };
            w.LaunchingExternalUriScheme += delegate(object sender, CoreWebView2LaunchingExternalUriSchemeEventArgs e) {
                e.Cancel = true;
                if (active == t) Later(delegate { Notice(L.T("Открытие внешних приложений отключено.")); });
            };
            // Documents with transparent backgrounds expect a white default canvas.
            w.ContentLoading += delegate {
                if (t.Controller!=null) t.Controller.DefaultBackgroundColor=Color.White;
            };
            w.SourceChanged += delegate {
                if (!Address.IsWeb(w.Source)) return;
                t.Url = w.Source;
                if (active == t) { SyncAddress(t.Url); RefreshHeader(); }
            };
            w.HistoryChanged += delegate {
                t.BackAvailable=w.CanGoBack;
                t.ForwardAvailable=w.CanGoForward;
                if (active==t) RefreshHeader();
            };
            w.DocumentTitleChanged += delegate {
                t.Title = PageTitle(w.DocumentTitle, t.Url);
                if (active == t) Text = t.Title + TitleSuffix;
                RefreshHeader();
            };
            w.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs e) {
                if (e.NavigationId!=t.Navigation) return;
                t.Busy = false;
                if (Address.IsWeb(w.Source)) t.Url = w.Source;
                t.Title = PageTitle(w.DocumentTitle, t.Url);
                if (e.IsSuccess && prefs.KeepHistory && !privateSession)
                {
                    prefs.Visit(t.Title, t.Url);
                    Changed(true);
                }
                if (active == t) { SyncAddress(t.Url); Text = t.Title + TitleSuffix; }
                SessionChanged();
                UpdateTimer();
                RefreshHeader();
            };
            w.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e) {
                e.Handled = true;
                string target = e.Uri;
                if (e.IsUserInitiated && Address.IsWeb(target)) Later(delegate { NewTab(target); });
            };
            w.DownloadStarting += delegate(object sender, CoreWebView2DownloadStartingEventArgs e) {
                var download=e.DownloadOperation;
                if (download.State!=CoreWebView2DownloadState.InProgress) return;
                t.Transfers++;
                UpdateTimer();
                EventHandler<object> complete=null;
                complete=delegate {
                    if (closing || download.State==CoreWebView2DownloadState.InProgress) return;
                    download.StateChanged-=complete;
                    t.Transfers=Math.Max(0,t.Transfers-1);
                    UpdateTimer();
                };
                download.StateChanged+=complete;
            };
            w.IsDocumentPlayingAudioChanged += delegate {
                if(closing || t.Controller==null || t.Web!=w)return;
                t.Playing = w.IsDocumentPlayingAudio;
                AudioChanged(t);
                if (t.Playing) Wake(t);
                UpdateTimer();
                RefreshHeader();
            };
            w.IsMutedChanged += delegate { t.Muted = w.IsMuted; RefreshHeader(); };
            w.ProcessFailed += delegate(object sender, CoreWebView2ProcessFailedEventArgs e) {
                bool browser = e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited;
                if (browser || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                    Later(delegate {
                        if (browser) { engine = null; DiscardReserve(); }
                        if (tabs.Contains(t) && t.Controller != null)
                            FailTab(t, L.T("Процесс страницы остановлен. Попробуйте снова."));
                    });
            };
            t.Controller.AcceleratorKeyPressed += delegate(object sender, CoreWebView2AcceleratorKeyPressedEventArgs e) {
                if (e.KeyEventKind != CoreWebView2KeyEventKind.KeyDown &&
                    e.KeyEventKind != CoreWebView2KeyEventKind.SystemKeyDown) return;
                Action action = Shortcut((Keys)e.VirtualKey | ModifierKeys);
                if (action != null) { e.Handled = true; Later(action); }
            };
            t.Controller.MoveFocusRequested += delegate(object sender, CoreWebView2MoveFocusRequestedEventArgs e) {
                e.Handled = true;
                Later(FocusAddress);
            };
            t.Controller.GotFocus += delegate {
                if (finder!=null && t==active) Later(delegate {
                    if (finder!=null && !finder.ContainsFocus) DismissFinder(false);
                });
            };
        }

        static string PageTitle(string title, string url)
        {
            Uri uri;
            string fallback=Uri.TryCreate(url,UriKind.Absolute,out uri)?uri.Host:"BrowseTIN";
            if (String.IsNullOrWhiteSpace(title)) return fallback;
            string s = new string(title.Take(160).Where(c => !Char.IsControl(c) &&
                Char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray());
            return s.Length == 0 ? fallback : s;
        }

        void StopLoading()
        {
            var t=active;
            if(!t.Busy) return;
            t.Busy=false;
            if(t.Web!=null)
            {
                try { t.Web.Stop(); }
                catch(Exception) { FailTab(t,L.T("Загрузка отменена. Повторите при необходимости.")); }
            }
            else
            {
                // A controller created after cancellation is closed, never attached.
                ClearMedia(t);
                t.InitEpoch++;
                t.Pending="";
                t.Error=L.T("Загрузка отменена. Повторите при необходимости.");
                RefreshPage();
            }
            UpdateTimer();
            RefreshHeader();
        }

        void Reload()
        {
            if (active.Error != "") Navigate(active.Url);
            else if (active.Web != null) active.Web.Reload();
            else if (active.Home) search.Focus();
        }

        void Back() { if (active.Web != null && active.Web.CanGoBack) active.Web.GoBack(); }
        void Forward() { if (active.Web != null && active.Web.CanGoForward) active.Web.GoForward(); }

        void Favorite()
        {
            if (active.Home) { LibraryMenu(false); return; }
            prefs.Toggle(active.Title, active.Url);
            StarPulse();
            Changed();
            Notice(prefs.Marked(active.Url) ? L.T("Добавлено в закладки") : L.T("Закладка удалена"));
        }

        void Downloads()
        {
            var w = active.Web ?? tabs.Select(t => t.Web).FirstOrDefault(web => web != null);
            if (w == null) { Notice(L.T("В этом сеансе ещё нет загрузок.")); return; }
            if (active.Web == null) ActivateTab(tabs.First(t => t.Web == w));
            if (w.IsDefaultDownloadDialogOpen) w.CloseDefaultDownloadDialog();
            else w.OpenDefaultDownloadDialog();
        }

        void FocusAddress() { address.Focus(); address.SelectAll(); }

        Action Shortcut(Keys k)
        {
            if (k==Keys.Escape && popup!=null) return delegate { if (popup!=null) popup.Close(); };
            switch (k)
            {
                case Keys.Control | Keys.L: case Keys.Alt | Keys.D: case Keys.F6: return FocusAddress;
                case Keys.Control | Keys.Oemcomma: return SettingsMenu;
                case Keys.Control | Keys.Shift | Keys.N: return OpenNotes;
                case Keys.Control | Keys.Shift | Keys.P: return OpenPrivate;
                case Keys.Control | Keys.Shift | Keys.X: return Extensions;
                case Keys.Control | Keys.K: return OpenFinder;
                case Keys.Control | Keys.T: return delegate { NewTab(null); };
                case Keys.Control | Keys.W: case Keys.Control | Keys.F4: return delegate { CloseTab(active); };
                case Keys.Control | Keys.Shift | Keys.T: return UndoClose;
                case Keys.Control | Keys.D: return Favorite;
                case Keys.Control | Keys.J: return Downloads;
                case Keys.Shift | Keys.Escape: return MemoryReport;
                case Keys.Control | Keys.H: return delegate { LibraryMenu(true); };
                case Keys.Control | Keys.Shift | Keys.O: return delegate { LibraryMenu(false); };
                case Keys.Alt | Keys.Home: return GoHome;
                case Keys.F5: case Keys.Control | Keys.R: return Reload;
                case Keys.Alt | Keys.Left: return Back;
                case Keys.Alt | Keys.Right: return Forward;
                case Keys.Control | Keys.Tab: case Keys.Control | Keys.Shift | Keys.Tab:
                    return delegate { ActivateTab(tabs[(tabs.IndexOf(active) + tabs.Count +
                        ((k & Keys.Shift) == 0 ? 1 : -1)) % tabs.Count]); };
            }
            if (k >= (Keys.Control | Keys.D1) && k <= (Keys.Control | Keys.D9))
                return delegate {
                    int i = (int)(k & Keys.KeyCode) - (int)Keys.D1;
                    if (i == 8) i = tabs.Count - 1;
                    if (i < tabs.Count) ActivateTab(tabs[i]);
                };
            return null;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if(active.Home && popup==null && finder==null && heldPin==null)
            {
                if(keyData==(Keys.Control|Keys.Alt|Keys.G)){GridMenu();return true;}
                if(keyData==(Keys.Control|Keys.Alt|Keys.Z)){UndoGrid();return true;}
                if(Shelf && pinStarts.Count>1 && (keyData==(Keys.Alt|Keys.PageDown) || keyData==(Keys.Alt|Keys.PageUp)))
                {ChangePins((keyData&Keys.KeyCode)==Keys.PageUp?-1:1);return true;}
            }
            if(heldPin!=null && keyData==Keys.Escape){FinishPin(false);return true;}
            Action a = Shortcut(keyData);
            if (a == null) return base.ProcessCmdKey(ref msg, keyData);
            a();
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(!testing && e.CloseReason==CloseReason.UserClosing && tabs.Any(t=>t.Transfers>0) &&
                MessageBox.Show(this,L.T("Есть незавершённые загрузки. Закрыть браузер и прервать их?"),
                    "BrowseTIN",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes) e.Cancel=true;
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            CaptureSession();
            closing = true;
            if (popup!=null) popup.Dispose();
            sleeper.Stop();
            mediaClock.Dispose();
            pinClock.Dispose();
            widgetTick.Dispose();
            DiscardReserve();
            Flush();
            foreach (var t in tabs) Release(t);
            sleeper.Dispose();
            saveTimer.Dispose();
            DisposeUI();
            base.OnFormClosed(e);
        }
    }
}
