using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        bool importing;
        async void ChooseImage()
        {
            if (importing) return;
            string name;
            using (var dialog=new OpenFileDialog {
                Title=L.T("Логотип новой вкладки"),
                Filter=L.T("Изображения|*.jpg;*.jpeg;*.png;*.webp"),
                CheckFileExists=true,Multiselect=false,RestoreDirectory=true
            })
            {
                if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                name=dialog.FileName;
            }
            importing=true;
            try
            {
                bool webp=String.Equals(Path.GetExtension(name),".webp",StringComparison.OrdinalIgnoreCase);
                if (new FileInfo(name).Length>(webp?1:12)*1024*1024)
                {
                    Notice(webp?L.T("Для WebP выберите файл до 1 МиБ."):L.T("Выберите файл до 12 МиБ."));
                    return;
                }
                byte[] source=File.ReadAllBytes(name);
                if (webp) source=await DecodeWebP(source);
                if (closing) return;
                byte[] copy=await Task.Run(()=>FitImage(source));
                if (closing) return;
                Directory.CreateDirectory(root);
                Preferences.WriteSafely(CustomFile,copy);
                prefs.CustomImage=prefs.ShowArtwork=true;
                DropBanner();
                LayoutPage();
                Changed();
                if (!active.Home) NewTab(null);
            }
            catch (Exception) { if (!closing) Notice(L.T("Не удалось открыть картинку. Выберите другой PNG, JPEG или WebP.")); }
            finally { importing=false; }
        }

        // Keep only a small, local preview. Never retain the source path in preferences.
        static byte[] FitImage(byte[] bytes)
        {
            using (var input=new MemoryStream(bytes))
            using (var src=Image.FromStream(input))
            {
                if ((long)src.Width*src.Height>32000000) throw new InvalidDataException();
                double ratio=Math.Min(1,Math.Min(1200.0/src.Width,840.0/src.Height));
                using (var preview=new Bitmap(Math.Max(1,(int)(src.Width*ratio)),Math.Max(1,(int)(src.Height*ratio))))
                using (var g=Graphics.FromImage(preview))
                using (var output=new MemoryStream())
                {
                    g.Clear(Color.Black);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src,0,0,preview.Width,preview.Height);
                    preview.Save(output,ImageFormat.Jpeg);
                    return output.ToArray();
                }
            }
        }

        // A dedicated, invisible WebView decodes WebP only on explicit import.
        // The local document has no network sources, links, forms or host objects.
        async Task<byte[]> DecodeWebP(byte[] bytes)
        {
            var env=await GetEngine();
            if (closing) throw new OperationCanceledException();
            var controller=await env.CreateCoreWebView2ControllerAsync(Handle);
            try
            {
                controller.IsVisible=false;
                var web=controller.CoreWebView2;
                web.Settings.AreHostObjectsAllowed=false;
                var result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                web.WebMessageReceived+=delegate(object sender,CoreWebView2WebMessageReceivedEventArgs e) {
                    if (e.Source=="about:blank") result.TrySetResult(e.TryGetWebMessageAsString());
                };
                string payload=Convert.ToBase64String(bytes);
                web.NavigateToString(@"<!doctype html><meta http-equiv='Content-Security-Policy'
                    content=""default-src 'none'; img-src data:; script-src 'unsafe-inline'"">
                    <script>
                    const send = data => chrome.webview.postMessage(data), image = new Image();
                    image.onerror = () => send('');
                    image.onload = () => {
                      const k=Math.min(1,1200/image.width,840/image.height);
                      const c=document.createElement('canvas');
                      c.width=Math.max(1,image.width*k); c.height=Math.max(1,image.height*k);
                      const ctx=c.getContext('2d');
                      ctx.drawImage(image,0,0,c.width,c.height);
                      send(c.toDataURL('image/png').split(',')[1]);
                    };
                    image.src='data:image/webp;base64,"+payload+"';</script>");
                if (await Task.WhenAny(result.Task,Task.Delay(10000))!=result.Task) throw new TimeoutException();
                return Convert.FromBase64String(await result.Task);
            }
            finally { controller.Close(); }
        }
    }
}
