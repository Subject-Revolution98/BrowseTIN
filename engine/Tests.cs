using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TinEngine
{
    internal static class Tests
    {
        static int count;
        static void Check(bool pass,string label){if(!pass)throw new Exception("FAIL: "+label);count++;Console.WriteLine("OK "+label);}
        [STAThread] static void Main()
        {
            var doc=Html.Parse("<!doctype html><html><head><title>Example &amp; test</title>"+
                "<style>p{color:red}.card p{color:#123456}#hero{font-size:24px} .off{display:none}</style></head>"+
                "<body><div class='card'><h1 id='hero'>Hello</h1><p>Some <b>bold</b> text &lt;ok&gt;</p>"+
                "<p class='off'>hidden phrase</p><a href='/next' title='a > b'>Click here</a><script>malicious()</script><img alt='cat'>"+
                "<hr><ul><li>one<li>two</ul></div></body></html>");
            Check(doc.Title=="Example & test","HTML entities and title");
            Check(doc.Root.Find("script")==null,"scripts not executed or rendered");
            Check(doc.Root.Find("a").Get("title")=="a > b","quoted greater-than");
            Check(doc.Root.Find("a").Get("href")=="/next","link attribute");
            Check(doc.Root.Find("img").Get("alt")=="cat","image alt");
            Check(doc.Root.Find("li").PlainText()=="one","implicit list closing");
            var css=new Css(doc);var p=doc.Root.Find("p");
            Check(css.For(p,new Style()).Color.ToArgb()==ColorTranslator.FromHtml("#123456").ToArgb(),"CSS descendant specificity");
            Check(css.For(doc.Root.Find("h1"),new Style()).Size==24,"CSS font size");
            var origin=new Uri("https://example.com/a");
            Check(Network.Resolve(origin,"/x").AbsoluteUri=="https://example.com/x","relative address");
            foreach(string unsafeLink in new[]{"javascript:alert(1)","file:///C:/Windows","data:text/html,x","https://user:pass@example.org/"})
                Check(Network.Resolve(origin,unsafeLink)==null,"blocked scheme or credentials");
            using(var bitmap=new Bitmap(420,900))
            using(var g=Graphics.FromImage(bitmap))
            using(var layout=new PageLayout(doc,g,420))
            {
                var words=layout.Items.Where(i=>!i.Fill).ToArray();
                Check(words.Any(i=>i.Text=="Hello"),"heading drawn");
                Check(words.Any(i=>i.Text=="bold"&&i.Font.Bold),"inline bold applied");
                Check(!words.Any(i=>i.Text=="hidden"||i.Text.Contains("malicious")),"hidden content excluded");
                Check(words.Any(i=>i.Text=="[cat]"),"image placeholder drawn");
                var link=words.First(i=>i.Href=="/next");
                Check(layout.LinkAt(new Point(link.Bounds.Left,link.Bounds.Top))=="/next","link hit testing");
                g.Clear(Color.White);layout.Draw(g,new Rectangle(0,0,420,900));
                bool nonWhite=false;
                for(int y=0;y<Math.Min(layout.Height,900);y+=2)
                    for(int x=0;x<420;x+=2) if(bitmap.GetPixel(x,y).ToArgb()!=Color.White.ToArgb()) nonWhite=true;
                Check(nonWhite,"real GDI raster pixels");
                Check(layout.Height>60,"document flow height");
            }
            using(var bitmap=new Bitmap(120,400))
            using(var g=Graphics.FromImage(bitmap))
            using(var layout=new PageLayout(Html.Parse("<p>one two three four five six seven eight nine ten</p>"),g,120))
                Check(layout.Items.Where(i=>!i.Fill).Select(i=>i.Bounds.Y).Distinct().Count()>1,"narrow layout wraps");
            NetworkTest().GetAwaiter().GetResult();
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new Lab())
            {
                form.Show();Application.DoEvents();
                using(var process=Process.GetCurrentProcess())
                    Console.WriteLine("LAB startup: {0:F1} MiB working set; {1:F1} MiB private bytes",
                        process.WorkingSet64/1048576.0,process.PrivateMemorySize64/1048576.0);
                Check(!Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Any(m=>m.ModuleName.IndexOf("WebView2",StringComparison.OrdinalIgnoreCase)>=0),
                    "no WebView2 loaded");
                form.Close();
            }
            Console.WriteLine("OK: "+count+" engine checks");
        }
        static async Task NetworkTest()
        {
            var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
            int port=((IPEndPoint)listener.LocalEndpoint).Port;
            var server=Task.Run(async delegate {
                using(var socket=await listener.AcceptTcpClientAsync())
                using(var stream=socket.GetStream())
                {
                    byte[] request=new byte[4096];await stream.ReadAsync(request,0,request.Length);
                    byte[] body=Encoding.UTF8.GetBytes("<html><body><h1>Local network check</h1></body></html>");
                    byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(head,0,head.Length);await stream.WriteAsync(body,0,body.Length);
                }
            });
            try
            {
                using(var network=new Network())
                using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                {
                    var result=await network.Load(new Uri("http://127.0.0.1:"+port+"/"),cancel.Token);
                    Check(Html.Parse(result.Text).Root.Find("h1").PlainText()=="Local network check","actual HTTP -> HTML");
                    Check(result.Bytes>0,"actual downloaded bytes");
                }
                await server;
            }
            finally{listener.Stop();}
        }
    }
}
