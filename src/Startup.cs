using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        // A single hidden, unbound about:blank controller. Transfer ownership
        // BEFORE awaiting so two fast Ctrl+T navigations never share a page.
        Task<CoreWebView2Controller> reserve;

        async Task<CoreWebView2Controller> CreateSurface()
        {
            var env=await GetEngine();
            if (closing) throw new OperationCanceledException();
            CoreWebView2Controller c;
            if(privateSession)
            {
                var options=env.CreateCoreWebView2ControllerOptions();
                options.ProfileName="Private";
                options.IsInPrivateModeEnabled=true;
                c=await env.CreateCoreWebView2ControllerAsync(Handle,options);
                if(!c.CoreWebView2.Profile.IsInPrivateModeEnabled)
                { c.Close(); throw new InvalidOperationException("InPrivate profile not available."); }
            }
            else c=await env.CreateCoreWebView2ControllerAsync(Handle);
            try
            {
                if (closing) throw new OperationCanceledException();
                c.IsVisible=false;
                c.Bounds=ViewBounds;
                c.DefaultBackgroundColor=System.Drawing.Color.Black;
                c.AllowExternalDrop=false;
                return c;
            }
            catch { c.Close(); throw; }
        }

        async void Warm()
        {
            if (closing || !prefs.PrepareNextPage || reserve!=null || Minimized || !active.Home ||
                !tabs.Any(t=>t.Controller!=null)) return;
            var task=reserve=CreateSurface();
            try { await task; }
            catch { if (reserve==task) reserve=null; }
        }

        async void DiscardReserve()
        {
            var task=reserve;
            reserve=null;
            if (task==null) return;
            try { (await task).Close(); }
            catch (Exception) { } // May already have exited with WebView2.
        }

        void ReleaseUnusedSurface()
        {
            if (tabs.All(t=>t.Controller==null)) DiscardReserve();
        }

        async Task<CoreWebView2Profile> GetProfile()
        {
            var web=tabs.Select(t=>t.Web).FirstOrDefault(w=>w!=null);
            if (web!=null) return web.Profile;
            var task=reserve??(reserve=CreateSurface());
            try { return (await task).CoreWebView2.Profile; }
            catch { if (reserve==task) reserve=null; throw; }
        }

        void Tune(CoreWebView2Profile profile)
        {
            profile.PreferredColorScheme=prefs.DarkSites ? CoreWebView2PreferredColorScheme.Dark :
                CoreWebView2PreferredColorScheme.Auto;
            profile.PreferredTrackingPreventionLevel=prefs.StrictTracking ?
                CoreWebView2TrackingPreventionLevel.Strict : CoreWebView2TrackingPreventionLevel.Balanced;
        }

        void ApplyOptions()
        {
            L.Use(prefs.Locale);
            address.Hint=L.T("Поиск или адрес сайта");
            address.AccessibleName=L.T("Адресная строка");
            search.AccessibleName=L.T("Поиск на новой вкладке");
            foreach (var t in tabs) if (t.Home) t.Title=HomeTitle;
            if (!prefs.Animate) StopMotion();
            if (!prefs.SaveMemory) foreach (var t in tabs) Wake(t);
            var web=tabs.Select(t=>t.Web).FirstOrDefault(w=>w!=null);
            if (web!=null) Tune(web.Profile);
            if (!prefs.PrepareNextPage || web==null) DiscardReserve();
            else if (active.Home) Warm();
            UpdateTimer();
            if(prefs.HidePlayer){foreach(var tab in tabs)ClearMedia(tab);}
            else foreach(var tab in tabs.Where(t=>t.Playing && t.MediaOrder==0))AudioChanged(tab);
            PlanPlayer();
            DropBanner();
            if(prefs.Wallpaper==0)DropWallpaper();
            // Cards are keyed by the settings that affect their construction.
            ScheduleWidgets();
            RefreshPage();
            Changed();
        }
    }
}
