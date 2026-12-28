using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace TinEngine
{
    internal sealed class PaintItem
    {
        internal Rectangle Bounds;
        internal string Text,Href;
        internal Color Color;
        internal Font Font;
        internal bool Fill;
    }

    internal sealed class PageLayout : IDisposable
    {
        readonly Css css;
        readonly Graphics graphics;
        
        readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
        internal readonly List<PaintItem> Items=new List<PaintItem>();
        int left,right,x,y,lineHeight;
        bool pendingSpace;
        internal int Height { get { return y+lineHeight+24; } }
        internal PageLayout(Document doc,Graphics g,int pageWidth)
        {
            graphics=g;css=new Css(doc);int width=Math.Max(100,pageWidth);left=12;right=width-12;x=left;y=10;
            Node body=doc.Body;
            Style initial=new Style();
            if(body.Tag=="body")
            {
                // Inherit styles specified on the HTML element.
                if(body.Parent!=null)initial=css.For(body.Parent,initial);
            }
            Render(body,initial,null);
            Break();
        }
        Font FontFor(Style s)
        {
            FontStyle flags=(s.Bold?FontStyle.Bold:FontStyle.Regular)|(s.Italic?FontStyle.Italic:FontStyle.Regular)|
                (s.Underline?FontStyle.Underline:FontStyle.Regular);
            string key=s.Size.ToString(System.Globalization.CultureInfo.InvariantCulture)+"/"+flags;
            Font f;
            if(!fonts.TryGetValue(key,out f)){f=new Font("Segoe UI",s.Size,flags,GraphicsUnit.Pixel);fonts.Add(key,f);}
            return f;
        }
        const TextFormatFlags Options=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
        void Break()
        {
            if(lineHeight>0){y+=lineHeight+3;lineHeight=0;}
            x=left;pendingSpace=false;
        }
        void Word(string word,Style s,string href)
        {
            if(word.Length==0||Items.Count>=30000||y>800000)return;
            if(word.Length>4096)word=word.Substring(0,4096)+"…";
            var font=FontFor(s);
            // Bound long tokens and wrap without allocating an unbounded GDI bitmap.
            int max=Math.Max(12,(right-left)/Math.Max(5,(int)(s.Size*.7)));
            while(word.Length>max*2)
            {
                Word(word.Substring(0,max),s,href);word=word.Substring(max);
            }
            var size=TextRenderer.MeasureText(graphics,word,font,new Size(Int32.MaxValue,Int32.MaxValue),Options);
            int space=pendingSpace&&x>left?TextRenderer.MeasureText(graphics," ",font,new Size(100,100),Options).Width:0;
            if(x+space+size.Width>right&&x>left){Break();space=0;}
            if(size.Width>right-left && word.Length>1)
            {
                int cut=Math.Max(1,word.Length/2);Word(word.Substring(0,cut),s,href);Break();Word(word.Substring(cut),s,href);return;
            }
            x+=space;
            Items.Add(new PaintItem{Bounds=new Rectangle(x,y,Math.Max(1,size.Width),Math.Max(1,size.Height)),
                Text=word,Href=href,Color=s.Color,Font=font});
            x+=Math.Max(1,size.Width);lineHeight=Math.Max(lineHeight,size.Height);pendingSpace=false;
        }
        void Text(string text,Style s,string href)
        {
            foreach(Match m in Regex.Matches(text??"",@"\s+|\S+"))
            {
                if(Items.Count>=30000||y>800000)return;
                if(Char.IsWhiteSpace(m.Value[0]))pendingSpace=true;else Word(m.Value,s,href);
            }
        }
        void Render(Node n,Style inherited,string link)
        {
            if(Items.Count>=30000||y>800000)return;
            if(n.Tag=="#text"){Text(n.Text,inherited,link);return;}
            Style s=n.Tag=="#document"?inherited:css.For(n,inherited);
            if(s.Hidden)return;
            if(n.Tag=="a"&&!String.IsNullOrEmpty(n.Get("href")))link=n.Get("href");
            if(n.Tag=="br"){if(lineHeight==0)y+=(int)s.Size+3;else Break();return;}
            if(n.Tag=="img"){string alt=n.Get("alt");Text(alt==""?"[image]":"["+alt+"]",s,link);return;}
            if(n.Tag=="video"||n.Tag=="audio")return;
            if(n.Tag=="hr")
            {
                Break();y+=6;Items.Add(new PaintItem{Fill=true,Color=Color.LightGray,Bounds=new Rectangle(left,y,Math.Max(1,right-left),1)});y+=7;return;
            }
            int previousLeft=left,previousRight=right,top=y,index=Items.Count,boxLeft=left,boxRight=right;
            if(s.Block)
            {
                Break();y+=s.Margin;top=y;
                int pad=Math.Min(s.Padding,Math.Max(0,(right-left-24)/2));
                int indent=n.Tag=="ul"||n.Tag=="ol"||n.Tag=="blockquote"?Math.Min(20,Math.Max(0,(right-left-24)/2)):0;
                left+=pad+indent;right-=pad;x=left;y+=pad;
            }
            if(n.Tag=="li")Text("• ",s,link);
            foreach(Node child in n.Children)Render(child,s,link);
            if(s.Block)
            {
                Break();y+=s.Padding;
                if(s.Background.A>0 && y>top)
                    Items.Insert(index,new PaintItem{Fill=true,Color=s.Background,Bounds=new Rectangle(boxLeft,top,Math.Max(1,boxRight-boxLeft),y-top)});
                y+=s.Margin;left=previousLeft;right=previousRight;x=left;
            }
        }
        internal void Draw(Graphics g,Rectangle clip)
        {
            foreach(PaintItem item in Items)
            {
                if(!item.Bounds.IntersectsWith(clip))continue;
                if(item.Fill){using(var brush=new SolidBrush(item.Color))g.FillRectangle(brush,item.Bounds);}
                else TextRenderer.DrawText(g,item.Text,item.Font,item.Bounds,item.Color,Options);
            }
        }
        internal string LinkAt(Point point)
        {
            for(int i=Items.Count-1;i>=0;i--)
                if(!Items[i].Fill&&Items[i].Href!=null&&Items[i].Bounds.Contains(point))return Items[i].Href;
            return null;
        }
        public void Dispose()
        {
            foreach(Font f in fonts.Values)f.Dispose();
            fonts.Clear();Items.Clear();
        }
    }

    internal sealed class PageView : ScrollableControl
    {
        Document doc;
        PageLayout layout;
        internal event Action<string> LinkClicked;
        internal PageView()
        {
            AutoScroll=true;DoubleBuffered=true;BackColor=Color.White;
            SetStyle(ControlStyles.ResizeRedraw,true);
        }
        internal void ShowDocument(Document value){doc=value;AutoScrollPosition=Point.Empty;Relayout();}
        protected override void OnResize(EventArgs e){base.OnResize(e);Relayout();}
        void Relayout()
        {
            if(doc==null||!IsHandleCreated)return;
            if(layout!=null){layout.Dispose();layout=null;}
            using(var g=CreateGraphics())layout=new PageLayout(doc,g,Math.Max(120,ClientSize.Width-SystemInformation.VerticalScrollBarWidth));
            AutoScrollMinSize=new Size(0,layout.Height);Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(layout==null)return;
            Point shift=AutoScrollPosition;
            e.Graphics.TranslateTransform(shift.X,shift.Y);
            Rectangle clip=new Rectangle(e.ClipRectangle.X-shift.X,e.ClipRectangle.Y-shift.Y,e.ClipRectangle.Width,e.ClipRectangle.Height);
            layout.Draw(e.Graphics,clip);
        }
        string Hit(Point p){Point shift=AutoScrollPosition;return layout==null?null:layout.LinkAt(new Point(p.X-shift.X,p.Y-shift.Y));}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);Cursor=Hit(e.Location)!=null?Cursors.Hand:Cursors.Default;}
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);string url=Hit(e.Location);if(e.Button==MouseButtons.Left&&url!=null&&LinkClicked!=null)LinkClicked(url);
        }
        protected override void Dispose(bool disposing){if(disposing&&layout!=null)layout.Dispose();base.Dispose(disposing);}
    }
}
