using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        // Only thumbnails on YouTube watch pages. Never touch scripts, media,
        // video segment URLs, ads, cookies, player requests or other sites.
        internal static bool SkipVideoThumbnail(string page,string resource,CoreWebView2WebResourceContext context)
        {
            Uri p,r;
            if (context!=CoreWebView2WebResourceContext.Image ||
                !Uri.TryCreate(page,UriKind.Absolute,out p) ||
                !Uri.TryCreate(resource,UriKind.Absolute,out r)) return false;
            return p.Scheme=="https" && (p.Host=="www.youtube.com" || p.Host=="youtube.com" || p.Host=="m.youtube.com") &&
                p.AbsolutePath=="/watch" && r.Scheme=="https" && r.Host=="i.ytimg.com" &&
                (r.AbsolutePath.StartsWith("/vi/",StringComparison.Ordinal) ||
                 r.AbsolutePath.StartsWith("/vi_webp/",StringComparison.Ordinal) ||
                 r.AbsolutePath.StartsWith("/an_webp/",StringComparison.Ordinal));
        }

        void WireVideoMemory(Tab tab,CoreWebView2 web)
        {
            // A narrow, image-only filter avoids routing other requests through C#.
            web.AddWebResourceRequestedFilter("https://i.ytimg.com/*",CoreWebView2WebResourceContext.Image);
            web.WebResourceRequested += delegate(object sender,CoreWebView2WebResourceRequestedEventArgs e) {
                if (!prefs.LightVideo || !SkipVideoThumbnail(tab.Url,e.Request.Uri,e.ResourceContext)) return;
                e.Response=web.Environment.CreateWebResourceResponse(new MemoryStream(new byte[0]),204,
                    "No Content","Cache-Control: no-store\r\nContent-Length: 0");
                tab.SkippedThumbnails++;
            };
        }

        void ToggleLightVideo()
        {
            prefs.LightVideo=!prefs.LightVideo;
            Changed();
            Notice(L.T("Настройка миниатюр изменена. Обновите страницу."));
        }

        static async Task<long> ReadJavaScriptHeap(CoreWebView2 web)
        {
            string json=await web.CallDevToolsProtocolMethodAsync("Runtime.getHeapUsage","{}");
            var result=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            return Convert.ToInt64(result["usedSize"],System.Globalization.CultureInfo.InvariantCulture);
        }

        internal static async Task<long[]> CollectPageHeap(CoreWebView2 web)
        {
            long before=await ReadJavaScriptHeap(web);
            await web.CallDevToolsProtocolMethodAsync("HeapProfiler.collectGarbage","{}");
            long after=await ReadJavaScriptHeap(web);
            return new[]{before,after};
        }

        async void ReclaimPageMemory()
        {
            var tab=active;
            var web=tab.Web;
            if (web==null || tab.Busy || tab.Transfers>0 || tab.CollectingHeap) return;
            tab.CollectingHeap=true;
            ulong navigation=tab.Navigation;
            try
            {
                var heap=await CollectPageHeap(web);
                if (!closing && active==tab && tabs.Contains(tab) && tab.Navigation==navigation && tab.Web==web)
                    Notice(String.Format(L.T("JS-память: {0} → {1}. Это не вся память страницы."),MiB(heap[0]),MiB(heap[1])));
            }
            catch (Exception) { if (!closing) Notice(L.T("Очистка JS-памяти недоступна.")); }
            finally { tab.CollectingHeap=false; }
        }
    }
}
