using System;
using System.Drawing;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed class CalendarGrid : Control
    {
        DateTime selected=DateTime.Today;
        readonly float d;
        public DateTime Value {get{return selected;} set{selected=value;Invalidate();}}
        public event Action Accept;
        public CalendarGrid(float dpi)
        {
            d=dpi; DoubleBuffered=true;TabStop=true;AccessibleName=L.T("Календарь");
            Size=new Size((int)(266*d),(int)(174*d));Margin=Padding.Empty;Cursor=Cursors.Hand;
        }
        int Offset {get {return ((int)selected.AddDays(1-selected.Day).DayOfWeek-(int)L.Culture.DateTimeFormat.FirstDayOfWeek+7)%7;}}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.ScaleTransform(d,d);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Art.Icon(g,"back",16,12,16,-1);Art.Icon(g,"forward",250,12,16,-1);
            Art.Label(g,selected.ToString("MMMM yyyy",L.Culture),34,0,198,24,14,238,true,"Segoe UI Semibold");
            for(int i=0;i<7;i++)
                Art.Label(g,L.Culture.DateTimeFormat.ShortestDayNames[((int)L.Culture.DateTimeFormat.FirstDayOfWeek+i)%7],i*38,26,38,20,12,159,true);
            for(int day=1;day<=DateTime.DaysInMonth(selected.Year,selected.Month);day++)
            {
                int slot=Offset+day-1,x=slot%7*38,y=46+slot/7*21;
                if(day==selected.Day)Art.PaintBox(g,x+5,y,28,20,8,Art.Accent,Color.Transparent);
                else if(selected.AddDays(day-selected.Day)==DateTime.Today) Art.PaintBox(g,x+5,y,28,20,8,Color.Transparent,Art.Accent);
                Art.Label(g,day.ToString(),x,y,38,20,13,day==selected.Day?12:230,true);
            }
            if(Focused && ShowFocusCues)Art.Box(g,1,1,264,172,8,-1,105);
        }
        void Shift(int months,int days)
        {
            try {selected=selected.AddMonths(months).AddDays(days);}
            catch(ArgumentOutOfRangeException) {return;}
            AccessibleDescription=selected.ToLongDateString();Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);Focus();int x=(int)(e.X/d),y=(int)(e.Y/d);
            if(y<25){if(x<35||x>231)Shift(x<35?-1:1,0);else {selected=DateTime.Today;Shift(0,0);}return;}
            if(y<46||y>=172)return;
            int day=(y-46)/21*7+x/38-Offset+1;
            if(day>0 && day<=DateTime.DaysInMonth(selected.Year,selected.Month)) {Shift(0,day-selected.Day);if(Accept!=null)Accept();}
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            switch(key) {
                case Keys.Enter:if(Accept==null)return false; Accept();break;
                case Keys.Left:Shift(0,-1);break;
                case Keys.Right:Shift(0,1);break;
                case Keys.Up:Shift(0,-7);break;
                case Keys.Down:Shift(0,7);break;
                case Keys.PageUp:Shift(-1,0);break;
                case Keys.PageDown:Shift(1,0);break;
                default:return base.ProcessCmdKey(ref msg,key);
            }
            return true;
        }
    }
}
