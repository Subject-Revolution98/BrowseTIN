using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TinEngine
{
    internal sealed class Result
    {
        internal Uri Address;
        internal string Text;
        internal int Bytes;
    }
    internal sealed class Network : IDisposable
    {
        internal static Uri Resolve(Uri page,string value)
        {
            if(String.IsNullOrWhiteSpace(value))return null;
            Uri uri;
            if(!Uri.TryCreate(page,value.Trim(),out uri))return null;
            if((uri.Scheme!=Uri.UriSchemeHttps&&uri.Scheme!=Uri.UriSchemeHttp)||String.IsNullOrEmpty(uri.Host)||uri.UserInfo!="")return null;
            return uri;
        }
        readonly HttpClient client=new HttpClient(new HttpClientHandler{
            AllowAutoRedirect=true,MaxAutomaticRedirections=6,
            AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate,
            UseCookies=false
        });
        internal Network()
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BrowseTIN-Engine-Lab/0.1");
            client.DefaultRequestHeaders.Accept.ParseAdd("text/html, application/xhtml+xml, text/plain;q=0.8");
        }
        internal async Task<Result> Load(Uri uri,CancellationToken token)
        {
            if(Resolve(uri,uri.AbsoluteUri)==null)throw new InvalidOperationException("Только HTTP(S).");
            using(HttpResponseMessage response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token))
            {
                response.EnsureSuccessStatusCode();
                Uri final=response.RequestMessage.RequestUri;
                if(Resolve(final,final.AbsoluteUri)==null)throw new InvalidOperationException("Недопустимый адрес перенаправления.");
                var type=response.Content.Headers.ContentType;
                string mime=type==null?"text/html":type.MediaType;
                if(mime!="text/html"&&mime!="application/xhtml+xml"&&mime!="text/plain")
                    throw new InvalidOperationException("Этот прототип пока открывает только HTML и текст: "+mime);
                const int Limit=2*1024*1024;
                using(var input=await response.Content.ReadAsStreamAsync())
                using(var buffer=new MemoryStream())
                {
                    byte[] bytes=new byte[16384];int read;
                    while((read=await input.ReadAsync(bytes,0,bytes.Length,token))>0)
                    {
                        if(buffer.Length+read>Limit)throw new InvalidOperationException("Лимит страницы: 2 МиБ.");
                        buffer.Write(bytes,0,read);
                    }
                    byte[] raw=buffer.ToArray();
                    Encoding encoding=Encoding.UTF8;
                    string charset=type==null?null:type.CharSet;
                    if(String.IsNullOrWhiteSpace(charset))
                    {
                        var m=Regex.Match(Encoding.ASCII.GetString(raw,0,Math.Min(raw.Length,4096)),@"charset\s*=\s*[""']?([a-zA-Z0-9_-]+)",RegexOptions.IgnoreCase);
                        if(m.Success)charset=m.Groups[1].Value;
                    }
                    if(!String.IsNullOrWhiteSpace(charset))
                    {
                        try{encoding=Encoding.GetEncoding(charset.Trim(' ','"','\''));}catch(ArgumentException){}
                    }
                    string text=encoding.GetString(raw).TrimStart('\uFEFF');
                    if(mime=="text/plain")text="<html><body><p>"+WebUtility.HtmlEncode(text)+"</p></body></html>";
                    return new Result{Address=final,Bytes=raw.Length,Text=text};
                }
            }
        }
        public void Dispose(){client.Dispose();}
    }

    internal sealed class Lab : Form
    {
        readonly PageView view=new PageView{Dock=DockStyle.Fill};
        readonly TextBox address=new TextBox{Dock=DockStyle.Fill,Font=new Font("Segoe UI",12),BorderStyle=BorderStyle.FixedSingle};
        readonly Label footer=new Label{Dock=DockStyle.Bottom,Height=29,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(12,0,0,0),ForeColor=Color.Gainsboro,BackColor=Color.FromArgb(24,24,24)};
        readonly Network network=new Network();
        readonly System.Windows.Forms.Timer monitor=new System.Windows.Forms.Timer{Interval=1000};
        readonly List<Uri> history=new List<Uri>();
        readonly Button back,forward;
        CancellationTokenSource cancel;
        Uri current;
        int position=-1;
        string status="Готов";
        bool closed;
        internal static readonly string Home=@"<!doctype html><html><head><title>BrowseTIN — собственный движок</title>
<style>body{color:#262b35;padding:24px}h1{font-size:34px;color:#101820}.callout{background:#eaf2fd;padding:16px;margin:8px}a{color:#165bb8}p{margin:8px}</style></head>
<body><h1>TIN Engine 0.1</h1><p>Собственный экспериментальный HTML/CSS-движок BrowseTIN.</p>
<div class='callout'><b>Без Chromium, WebView2 и Rust.</b><p>Введите URL в адресную строку или откройте тестовый сайт.</p></div>
<p><a href='https://example.com/'>Example.com</a> · <a href='https://www.iana.org/domains/reserved'>IANA</a> · <a href='https://www.w3.org/'>W3C</a></p>
<h2>Что поддерживается сейчас</h2><ul><li>HTTPS / HTTP, HTML, DOM, базовый CSS и ссылки</li><li>Прокрутка, перенос строк, история переходов</li><li>Собственный GDI-рендерер и статистика памяти</li></ul>
<p>JavaScript, внешние CSS, изображения, формы и видео пока не реализованы. YouTube не воспроизводится.</p></body></html>";
        internal Lab()
        {
            Text="BrowseTIN / TIN Engine 0.1 — LAB";Width=1180;Height=760;MinimumSize=new Size(620,360);
            BackColor=Color.FromArgb(24,24,24);
            var bar=new TableLayoutPanel{Dock=DockStyle.Top,Height=46,ColumnCount=6,Padding=new Padding(8,7,8,7),BackColor=Color.FromArgb(24,24,24)};
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,48));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,48));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,48));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,66));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,80));
            back=Button("←",delegate{MoveHistory(-1);});forward=Button("→",delegate{MoveHistory(1);});
            bar.Controls.Add(back,0,0);bar.Controls.Add(forward,1,0);bar.Controls.Add(Button("↻",delegate{if(current!=null)Go(current,false);}),2,0);
            bar.Controls.Add(address,3,0);bar.Controls.Add(Button("Go",Submit),4,0);bar.Controls.Add(Button("Home",HomePage),5,0);
            Controls.Add(view);Controls.Add(footer);Controls.Add(bar);
            address.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Submit();}};
            view.LinkClicked+=delegate(string link){Uri target=Network.Resolve(current??new Uri("https://example.com/"),link);if(target!=null)Go(target,true);else{status="Неподдерживаемая ссылка.";UpdateFooter();}};
            monitor.Tick+=delegate{UpdateFooter();};monitor.Start();
            Shown+=delegate{HomePage();};
        }
        Button Button(string title,Action action)
        {
            var b=new Button{Text=title,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Color.FromArgb(40,40,40),Margin=new Padding(1)};
            b.Click+=delegate{action();};return b;
        }
        void StopRequest(){if(cancel!=null){cancel.Cancel();cancel=null;}}
        void HomePage()
        {
            StopRequest();current=null;address.Text="";status="Локальная стартовая страница";
            Text="BrowseTIN / TIN Engine 0.1 — LAB";
            view.ShowDocument(Html.Parse(Home));UpdateFooter();Buttons();
        }
        void Submit()
        {
            string text=address.Text.Trim();
            if(text=="")return;
            if(!text.Contains("://")&&text.Contains(".")&&!text.Contains(" "))text="https://"+text;
            Uri target;
            if(!Uri.TryCreate(text,UriKind.Absolute,out target)||Network.Resolve(target,text)==null)
            {status="Введите HTTP(S) URL.";UpdateFooter();return;}
            Go(target,true);
        }
        void MoveHistory(int delta)
        {
            int index=position+delta;if(index<0||index>=history.Count)return;position=index;Go(history[index],false);
        }
        void Buttons(){back.Enabled=position>0;forward.Enabled=position+1<history.Count;}
        async void Go(Uri target,bool push)
        {
            StopRequest();
            var ticket=new CancellationTokenSource();cancel=ticket;ticket.CancelAfter(TimeSpan.FromSeconds(25));
            address.Text=target.AbsoluteUri;status="Загрузка…";UpdateFooter();
            var watch=Stopwatch.StartNew();
            try
            {
                Result result=await network.Load(target,ticket.Token);
                Document doc=await Task.Run(()=>Html.Parse(result.Text),ticket.Token);
                if(closed||cancel!=ticket)return;
                current=result.Address;address.Text=current.AbsoluteUri;
                if(push)
                {
                    if(position+1<history.Count)history.RemoveRange(position+1,history.Count-position-1);
                    history.Add(current);position=history.Count-1;
                }
                string title=doc.Title==""?current.Host:doc.Title;
                Text=title.Substring(0,Math.Min(title.Length,140))+" — TIN Engine LAB";
                view.ShowDocument(doc);
                status=String.Format("{0:N0} КБ · загрузка и layout {1} мс",result.Bytes/1024.0,watch.ElapsedMilliseconds);
            }
            catch(Exception ex)
            {
                if(!closed&&cancel==ticket)
                {
                    status="Не удалось открыть страницу";
                    view.ShowDocument(Html.Parse("<h1>Ошибка</h1><p>"+WebUtility.HtmlEncode(ex.Message)+"</p>"));
                }
            }
            finally
            {
                if(cancel==ticket)cancel=null;ticket.Dispose();
                if(!closed){Buttons();UpdateFooter();}
            }
        }
        void UpdateFooter()
        {
            using(var process=Process.GetCurrentProcess())
                footer.Text=String.Format("  TIN Engine · {0}  |  RAM WS {1:F1} МиБ  |  Private {2:F1} МиБ",
                    status,process.WorkingSet64/1048576.0,process.PrivateMemorySize64/1048576.0);
        }
        protected override void OnFormClosed(FormClosedEventArgs e){closed=true;StopRequest();monitor.Dispose();network.Dispose();base.OnFormClosed(e);}
        [STAThread] internal static void Main()
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Lab());
        }
    }
}
