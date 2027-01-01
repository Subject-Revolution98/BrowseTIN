using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("BrowseTIN 0.3.2")]
[assembly: AssemblyProduct("BrowseTIN")]
[assembly: AssemblyVersion("0.3.2.0")]
[assembly: AssemblyFileVersion("0.3.2.0")]
[assembly: AssemblyInformationalVersion("0.3.2")]

namespace BrowseTIN
{
    internal static class Program
    {
        internal const string ReleaseName="0.3.2";
        internal const string PreviewProfile="BrowseTIN-Preview-"+ReleaseName;
        internal static string ProfileDirectory(string local,bool preview) { return Path.Combine(local,preview?PreviewProfile:"BrowseTIN"); }
        // No user profile data are copied into this session. Retain the
        // explicitly selected network route so Private does not bypass a proxy.
        static void RunPrivate(string normalProfile)
        {
            Preferences settings;
            try { settings=Preferences.Load(Path.Combine(normalProfile,"preferences.json")); }
            catch(Exception)
            {
                MessageBox.Show(L.T("Не удалось прочитать сетевые настройки. Приватное окно не открыто."),"BrowseTIN");
                return;
            }
            string root=Path.Combine(Path.GetTempPath(),"BrowseTIN-Private-"+Guid.NewGuid().ToString("N"));
            try { Application.Run(new Browser(root,false,true,settings)); }
            finally
            {
                // Only this newly generated session folder is eligible for cleanup.
                // WebView2 may still shut down; use bounded retries and leave locked files alone.
                for(int attempt=0;attempt<4;attempt++)
                {
                    try { if(Directory.Exists(root)) Directory.Delete(root,true); break; }
                    catch(IOException) { System.Threading.Thread.Sleep(250); }
                    catch(UnauthorizedAccessException) { System.Threading.Thread.Sleep(250); }
                }
            }
        }
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool preview=Array.IndexOf(args,"--preview")>=0;
            var root=ProfileDirectory(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),preview);
            if(Array.IndexOf(args,"--private")>=0)
            {
                RunPrivate(root);
                return;
            }
            using (var single = new System.Threading.Mutex(false, preview?@"Local\BrowseTIN.Preview."+ReleaseName:@"Local\BrowseTIN.Desktop.01"))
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
