using System;
using System.Windows.Forms;
using System.IO;

namespace BrowseTIN
{
    // Interactive desktop test. Uses a new isolated profile, never the regular one.
    internal static class DesktopCheck
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desktop-"+Guid.NewGuid().ToString("N"));
            using (var b=new Browser(dir,true))
            {
                b.Shown+=async delegate {
                    try
                    {
                        var report=await b.CheckEngine();
                        if(!b.IsDisposed) MessageBox.Show(b,report,"BrowseTIN • WebView2",MessageBoxButtons.OK,MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        if(!b.IsDisposed) MessageBox.Show(b,ex.ToString(),"BrowseTIN • WebView2",MessageBoxButtons.OK,MessageBoxIcon.Error);
                    }
                    finally { if(!b.IsDisposed) b.Close(); }
                };
                Application.Run(b);
            }
        }
    }
}
