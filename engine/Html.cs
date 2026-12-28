using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace TinEngine
{
    internal sealed class Node
    {
        internal string Tag, Text;
        internal Node Parent;
        internal readonly List<Node> Children = new List<Node>();
        internal readonly Dictionary<string,string> Attr = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        internal Node(string tag,string text=null) { Tag=tag; Text=text; }
        internal string Get(string name) { string value; return Attr.TryGetValue(name,out value) ? value : ""; }
        internal void Add(Node child) { child.Parent=this; Children.Add(child); }
        internal Node Find(string tag)
        {
            if (Tag==tag) return this;
            foreach (Node n in Children) { Node found=n.Find(tag); if (found!=null) return found; }
            return null;
        }
        internal string PlainText() { return Tag=="#text"?Text:String.Concat(Children.Select(n=>n.PlainText())); }
    }

    internal sealed class Document
    {
        internal Node Root=new Node("#document");
        internal readonly List<string> Styles=new List<string>();
        internal string Title { get { Node n=Root.Find("title"); return n==null?"":n.PlainText().Trim(); } }
        internal Node Body { get { return Root.Find("body")??Root; } }
    }

    internal static class Html
    {
        static readonly HashSet<string> Void=new HashSet<string>("area base br col embed hr img input link meta param source track wbr".Split(' '));
        static readonly HashSet<string> Raw=new HashSet<string>(new[]{"script","style","noscript","iframe","object","template"});
        static readonly Regex Open=new Regex(@"^\s*([a-zA-Z][a-zA-Z0-9:_-]*)",RegexOptions.Compiled);
        static readonly Regex Attribute=new Regex(@"([^\s/=<>'""]+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+)))?",RegexOptions.Compiled);
        internal static Document Parse(string source)
        {
            if (source==null) source="";
            if (source.Length>2000000) throw new InvalidOperationException("HTML exceeds 2 million characters.");
            var doc=new Document();
            var stack=new List<Node>{doc.Root};
            int p=0,count=1;
            while(p<source.Length && count<16000)
            {
                int start=source.IndexOf('<',p);
                if(start<0) start=source.Length;
                if(start>p)
                {
                    string value=WebUtility.HtmlDecode(source.Substring(p,start-p));
                    stack[stack.Count-1].Add(new Node("#text",value)); count++;
                }
                p=start;
                if(p==source.Length) break;
                if(source.IndexOf("<!--",p,StringComparison.Ordinal)==p)
                {
                    int end=source.IndexOf("-->",p+4,StringComparison.Ordinal);
                    p=end<0?source.Length:end+3; continue;
                }
                int close=FindEnd(source,p+1);
                if(close<0) { stack[stack.Count-1].Add(new Node("#text",WebUtility.HtmlDecode(source.Substring(p)))); break; }
                string token=source.Substring(p+1,close-p-1); p=close+1;
                bool closing=token.StartsWith("/");
                Match m=Open.Match(closing?token.Substring(1):token);
                if(!m.Success) continue;
                string tag=m.Groups[1].Value.ToLowerInvariant();
                if(closing)
                {
                    for(int i=stack.Count-1;i>0;i--)
                        if(stack[i].Tag==tag) { stack.RemoveRange(i,stack.Count-i); break; }
                    continue;
                }
                if(Raw.Contains(tag))
                {
                    int end=source.IndexOf("</"+tag,p,StringComparison.OrdinalIgnoreCase);
                    if(tag=="style" && end>=p && doc.Styles.Count<32) doc.Styles.Add(source.Substring(p,Math.Min(end-p,100000)));
                    if(end<0) { p=source.Length; continue; }
                    int endTag=FindEnd(source,end+2); p=endTag<0?source.Length:endTag+1; continue;
                }
                // Handle the most common omitted end tags without a recursive parser.
                string current=stack[stack.Count-1].Tag;
                if((tag=="li"&&current=="li")||(tag=="p"&&current=="p")||
                    (tag=="tr"&&current=="tr")||((tag=="td"||tag=="th")&&(current=="td"||current=="th")))
                    stack.RemoveAt(stack.Count-1);
                var n=new Node(tag);
                string attrs=token.Substring(m.Length);
                foreach(Match a in Attribute.Matches(attrs))
                {
                    if(n.Attr.Count>=64) break;
                    string key=a.Groups[1].Value.ToLowerInvariant();
                    string value=a.Groups[2].Success?a.Groups[2].Value:a.Groups[3].Success?a.Groups[3].Value:a.Groups[4].Value;
                    if(!n.Attr.ContainsKey(key)) n.Attr.Add(key,WebUtility.HtmlDecode(value));
                }
                stack[stack.Count-1].Add(n);count++;
                if(!Void.Contains(tag)&&!token.TrimEnd().EndsWith("/")&&stack.Count<64) stack.Add(n);
            }
            return doc;
        }
        static int FindEnd(string s,int start)
        {
            char quote='\0';
            for(int i=start;i<s.Length;i++)
            {
                char c=s[i];
                if(quote!='\0') { if(c==quote)quote='\0'; }
                else if(c=='\''||c=='"')quote=c;
                else if(c=='>')return i;
            }
            return -1;
        }
    }

    internal sealed class Style
    {
        internal Color Color=Color.FromArgb(30,36,45),Background=Color.Transparent;
        internal float Size=15;
        internal bool Bold,Italic,Underline,Hidden,Block;
        internal int Margin=0,Padding=0;
        internal Style Inherit()
        {
            return new Style{Color=Color,Size=Size,Bold=Bold,Italic=Italic,Underline=Underline};
        }
    }

    internal sealed class Rule
    {
        internal string Selector,Declaration;
        internal int Specificity,Order;
    }

    internal sealed class Css
    {
        static readonly HashSet<string> Blocks=new HashSet<string>("html body div main section article header footer nav aside p h1 h2 h3 h4 h5 h6 ul ol li blockquote pre hr table tr form figure figcaption".Split(' '));
        static readonly HashSet<string> Hidden=new HashSet<string>("head title meta link script style base input button select textarea video audio source canvas svg".Split(' '));
        static readonly Regex Rules=new Regex(@"([^{}]+)\{([^{}]*)\}",RegexOptions.Compiled);
        static readonly Regex Simple=new Regex(@"^(\*|[a-zA-Z][a-zA-Z0-9-]*)?((?:[.#][\w-]+)*)$",RegexOptions.Compiled);
        static readonly Regex Parts=new Regex(@"([.#])([\w-]+)",RegexOptions.Compiled);
        readonly List<Rule> rules=new List<Rule>();
        internal Css(Document document)
        {
            foreach(string sheet in document.Styles)
            {
                string clean=Regex.Replace(sheet,@"/\*[\s\S]*?\*/","");
                foreach(Match pair in Rules.Matches(clean))
                {
                    if(rules.Count>=256)break;
                    foreach(string selector in pair.Groups[1].Value.Split(','))
                    {
                        string s=selector.Trim();
                        string[] parts=Regex.Split(s,@"\s+");
                        if(s.Length==0 || parts.Length>4 || !parts.All(part=>part.Length>0 && Simple.IsMatch(part))) continue;
                        int spec=s.Count(c=>c=='#')*100+s.Count(c=>c=='.')*10+parts.Count(part=>Char.IsLetter(part[0]));
                        rules.Add(new Rule{Selector=s,Specificity=spec,Order=rules.Count,Declaration=pair.Groups[2].Value});
                        if(rules.Count>=256) break;
                    }
                }
            }
            rules=rules.OrderBy(r=>r.Specificity).ThenBy(r=>r.Order).ToList();
        }
        static bool MatchOne(Node n,string token)
        {
            var m=Simple.Match(token);
            if(!m.Success)return false;
            string tag=m.Groups[1].Value;
            if(tag!=""&&tag!="*"&&!String.Equals(tag,n.Tag,StringComparison.OrdinalIgnoreCase))return false;
            foreach(Match part in Parts.Matches(m.Groups[2].Value))
            {
                string value=part.Groups[2].Value;
                if(part.Groups[1].Value=="#") { if(n.Get("id")!=value)return false; }
                else if(!Regex.Split(n.Get("class"),@"\s+").Contains(value))return false;
            }
            return true;
        }
        static bool Matches(Node node,string selector)
        {
            string[] tokens=Regex.Split(selector,@"\s+");
            if(!MatchOne(node,tokens[tokens.Length-1]))return false;
            Node cur=node.Parent;
            for(int i=tokens.Length-2;i>=0;i--)
            {
                while(cur!=null&&!MatchOne(cur,tokens[i]))cur=cur.Parent;
                if(cur==null)return false;
                cur=cur.Parent;
            }
            return true;
        }
        internal Style For(Node n,Style parent)
        {
            Style s=parent.Inherit();
            s.Block=Blocks.Contains(n.Tag);
            if(Hidden.Contains(n.Tag)||n.Attr.ContainsKey("hidden")){s.Hidden=true;return s;}
            if(n.Tag=="a") { s.Color=Color.FromArgb(15,98,190);s.Underline=true; }
            if(n.Tag=="b"||n.Tag=="strong")s.Bold=true;
            if(n.Tag=="em"||n.Tag=="i")s.Italic=true;
            if(n.Tag.Length==2&&n.Tag[0]=='h'&&n.Tag[1]>='1'&&n.Tag[1]<='6')
            { s.Size=30-(n.Tag[1]-'1')*3;s.Bold=true;s.Margin=8; }
            else if(n.Tag=="p"||n.Tag=="ul"||n.Tag=="ol"||n.Tag=="blockquote")s.Margin=6;
            if(n.Tag=="body")s.Padding=20;
            foreach(Rule r in rules)if(Matches(n,r.Selector))Apply(s,r.Declaration);
            Apply(s,n.Get("style"));
            return s;
        }
        static Color ReadColor(string value,Color fallback)
        {
            if(value=="transparent")return Color.Transparent;
            try
            {
                if(value.StartsWith("#")&&(value.Length==4||value.Length==7))return ColorTranslator.FromHtml(value);
                Color c=Color.FromName(value);
                return c.IsKnownColor?c:fallback;
            }
            catch { return fallback; }
        }
        static int Length(string value,int fallback,int max)
        {
            if(value.EndsWith("px"))value=value.Substring(0,value.Length-2);
            double size;
            if(!Double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out size)||Double.IsNaN(size)||Double.IsInfinity(size))return fallback;
            return (int)Math.Max(0,Math.Min(max,size));
        }
        static void Apply(Style s,string declaration)
        {
            foreach(string pair in declaration.Split(';'))
            {
                int colon=pair.IndexOf(':'); if(colon<0)continue;
                string key=pair.Substring(0,colon).Trim().ToLowerInvariant();
                string value=pair.Substring(colon+1).Replace("!important","").Trim().ToLowerInvariant();
                switch(key)
                {
                    case "color":s.Color=ReadColor(value,s.Color);break;
                    case "background":case "background-color":s.Background=ReadColor(value,s.Background);break;
                    case "font-size":s.Size=Math.Max(9,Length(value,(int)s.Size,60));break;
                    case "font-weight":s.Bold=value=="bold"||value=="600"||value=="700"||value=="800"||value=="900";break;
                    case "font-style":s.Italic=value=="italic";break;
                    case "text-decoration":s.Underline=value.Contains("underline");break;
                    case "display":s.Hidden=value=="none";if(value=="block")s.Block=true;else if(value=="inline")s.Block=false;break;
                    case "margin":s.Margin=Length(value,s.Margin,40);break;
                    case "padding":s.Padding=Length(value,s.Padding,40);break;
                }
            }
        }
    }
}
