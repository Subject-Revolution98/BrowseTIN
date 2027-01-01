using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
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
