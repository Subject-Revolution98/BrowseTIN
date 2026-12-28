using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("BrowseTIN 0.3.2beta2")]
[assembly: AssemblyProduct("BrowseTIN")]
[assembly: AssemblyVersion("0.3.2.0")]
[assembly: AssemblyFileVersion("0.3.2.2")]
[assembly: AssemblyInformationalVersion("0.3.2beta2-r2")]

namespace BrowseTIN
{
    internal static class Program
    {
        internal const string ReleaseName="0.3.2beta2";
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BrowseTIN");
            using (var single = new System.Threading.Mutex(false, @"Local\BrowseTIN.Desktop.01"))
            {
                bool obtained;
                try { obtained = single.WaitOne(0); }
                catch (System.Threading.AbandonedMutexException) { obtained = true; }
                if (!obtained)
                {
                    MessageBox.Show(L.T("BrowseTIN уже открыт. Новая вкладка — Ctrl+T."),"BrowseTIN");
                    return;
                }
                try { Application.Run(new Browser(root)); }
                finally { single.ReleaseMutex(); }
            }
        }
    }
}
