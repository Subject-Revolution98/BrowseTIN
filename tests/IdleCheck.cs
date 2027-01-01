using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace BrowseTIN
{
    // Run the production startup path on an isolated 0.3.0 profile. No test-mode
    // switches or injected web views. Report the UI and its own processes only.
    internal sealed partial class Browser
    {
        [STAThread]
        static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string dir=AppDomain.CurrentDomain.BaseDirectory;
            string profile=Path.Combine(dir,"idle-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            File.WriteAllText(Path.Combine(profile,"preferences.json"),
                "{\"Welcomed\":true,\"Preload\":true,\"ShowClock\":true,\"Engine\":\"DuckDuckGo\"}");
            var lines=new List<string>();
            int result=1;
            using(var b=new Browser(profile))
            {
                b.StartPosition=FormStartPosition.Manual;
                b.WindowState=FormWindowState.Normal;
                b.Location=new System.Drawing.Point(-12000,-12000);
                b.Size=new System.Drawing.Size(1280,830);
                b.ShowInTaskbar=false;
                b.Shown+=async delegate {
                    try
                    {
                        await Task.Delay(2800);
                        lines.Add(b.SampleIdle());
                        for(int i=1;i<20;i++) b.NewTab(null);
                        await Task.Delay(1400);
                        lines.Add(b.SampleIdle());
                        result=(b.engine==null && b.reserve==null && !b.motion.Enabled && b.tabs.Count==20 &&
                            b.tabs.All(t=>t.Controller==null)) ? 0 : 1;
                    }
                    catch(Exception e) { lines.Add(e.Message); }
                    finally
                    {
                        File.WriteAllLines(Path.Combine(dir,"idle-report.txt"),lines);
                        b.Close();
                    }
                };
                Application.Run(b);
            }
            return result;
        }
        string SampleIdle()
        {
            long ui,uiPrivate;
            using (var process=Process.GetCurrentProcess())
            {
                ui=process.WorkingSet64;
                uiPrivate=process.PrivateMemorySize64;
            }
            int sites=0;
            long web=0,webPrivate=0;
            if (engine!=null && engine.Status==TaskStatus.RanToCompletion)
            {
                foreach (int id in engine.Result.GetProcessInfos().Select(i=>i.ProcessId).Distinct())
                {
                    try
                    {
                        using (var process=Process.GetProcessById(id))
                        {
                            web+=process.WorkingSet64;
                            webPrivate+=process.PrivateMemorySize64;
                            sites++;
                        }
                    }
                    catch (ArgumentException) { }
                }
            }
            return String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} tabs; UI WS {1:F1} MiB; UI private {2:F1} MiB; WebView2 processes {3}; WebView2 sum WS {4:F1} MiB; WebView2 private {5:F1} MiB; engine {6}; animation {7}",
                tabs.Count,ui/1048576.0,uiPrivate/1048576.0,sites,web/1048576.0,webPrivate/1048576.0,
                engine==null?"none":engine.Status.ToString(),motion.Enabled);
        }
    }
}
