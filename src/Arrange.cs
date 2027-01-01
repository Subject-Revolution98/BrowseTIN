using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        WidgetCard heldPin, dropPin;
        Point pinOrigin;
        bool movingPin;

        internal static List<string> MergePins(IEnumerable<string> prior,IEnumerable<string> selected)
        {
            var keys=selected.Where(k=>WidgetCatalog.Keys.Contains(k)).Distinct().ToList();
            return prior.Where(keys.Contains).Concat(keys).Distinct().ToList();
        }

        void PinChanged(int index)
        {
            pinOffset=Math.Max(0,index);
            Changed();
            LayoutPage();
            ScheduleWidgets();
            Invalidate();
        }
        void MovePin(string key,int index)
        {
            var list=prefs.HomeWidgets;
            int before=list.IndexOf(key);
            if(prefs.LockWidgets || before<0 || index<0 || index>=list.Count || before==index)return;
            RememberGrid();
            list.RemoveAt(before);
            list.Insert(index,key);
            PinChanged(index);
        }
        void TogglePin(int id)
        {
            string key=WidgetCatalog.Keys[id];
            RememberGrid();
            if(prefs.HomeWidgets.Remove(key))
            {
                PinChanged(Math.Min(pinOffset,prefs.HomeWidgets.Count-1));
            }
            else
            {
                prefs.HomeWidgets.Add(key);
                prefs.Folded=pinsFolded=false;
                PinChanged(prefs.HomeWidgets.Count-1);
            }
        }
        void PinMenu(WidgetCard card)
        {
            string key=WidgetCatalog.Keys[card.Id];
            int index=prefs.HomeWidgets.IndexOf(key);
            if(index<0)return;
            var menu=MenuBox();
            if(!prefs.LockWidgets)
            {
                Option(menu,L.T("Широкая карточка"),()=>ToggleWidth(key),prefs.WideCards.Contains(key)?"✓":"");
                if(index>0)Option(menu,L.T("В начало"),()=>MovePin(key,0));
                if(index>0)Option(menu,L.T("Левее"),()=>MovePin(key,index-1));
                if(index+1<prefs.HomeWidgets.Count)Option(menu,L.T("Правее"),()=>MovePin(key,index+1));
                if(index+1<prefs.HomeWidgets.Count)Option(menu,L.T("В конец"),()=>MovePin(key,prefs.HomeWidgets.Count-1));
                if(menu.Items.Count>0)menu.Items.Add(new ToolStripSeparator());
                Option(menu,L.T("Убрать с главной"),()=>TogglePin(card.Id));
            }
            Option(menu,L.T("Мои раскладки"),GridMenu,"Ctrl+Alt+G");
            Option(menu,L.T("Виджеты на главной"),()=>ConfigureWidgets(this,true));
            Option(menu,L.T("Зафиксировать порядок"),delegate{prefs.LockWidgets=!prefs.LockWidgets;Changed();Invalidate(true);},prefs.LockWidgets?"✓":"");
            menu.Show(card,new Point(Math.Max(0,card.Width-Px(196)),Px(48)));
        }
        void BeginPin(WidgetCard card,Point point)
        {
            if(prefs.LockWidgets || !active.Home || !Shelf)return;
            heldPin=card;
            pinOrigin=point;
            card.Capture=true;
        }
        void DragPin(Point point)
        {
            if(heldPin==null)return;
            if(!movingPin && Math.Abs(point.X-pinOrigin.X)+Math.Abs(point.Y-pinOrigin.Y)<Px(6))return;
            movingPin=true;
            heldPin.Cursor=Cursors.SizeWE;
            var target=pinCards.FirstOrDefault(c=>c.Bounds.Contains(point));
            if(target==dropPin)return;
            if(dropPin!=null)dropPin.Invalidate();
            dropPin=target;
            if(dropPin!=null)dropPin.Invalidate();
            heldPin.Invalidate();
        }
        void FinishPin(bool commit)
        {
            var origin=heldPin;
            if(origin==null)return;
            var target=dropPin;
            bool reorder=commit && movingPin && target!=null && target!=origin;
            movingPin=false;
            heldPin=dropPin=null;
            origin.Capture=false;
            origin.Cursor=Cursors.Default;
            origin.Invalidate();
            if(target!=null)target.Invalidate();
            if(reorder)MovePin(WidgetCatalog.Keys[origin.Id],prefs.HomeWidgets.IndexOf(WidgetCatalog.Keys[target.Id]));
        }
        void WirePin(WidgetCard card)
        {
            tips.SetToolTip(card,L.T("Перетащите заголовок или нажмите ПКМ"));
            card.MouseDown+=delegate(object sender,MouseEventArgs e){
                if(e.Y>Px(54))return;
                if(e.Button==MouseButtons.Right || (e.Button==MouseButtons.Left && e.X>card.Width-Px(42)))
                {PinMenu(card);return;}
                if(e.Button==MouseButtons.Left)BeginPin(card,new Point(card.Left+e.X,card.Top+e.Y));
            };
            card.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(heldPin==card)DragPin(new Point(card.Left+e.X,card.Top+e.Y));
                else card.Cursor=e.Y>Px(54)?Cursors.Default:e.X>card.Width-Px(42)?Cursors.Hand:prefs.LockWidgets?Cursors.Default:Cursors.SizeAll;
            };
            card.MouseUp+=delegate(object sender,MouseEventArgs e){
                if(heldPin!=card)return;
                DragPin(new Point(card.Left+e.X,card.Top+e.Y));FinishPin(true);
            };
            card.MouseCaptureChanged+=delegate{if(card==heldPin && !card.Capture)FinishPin(false);};
        }
    }
}
