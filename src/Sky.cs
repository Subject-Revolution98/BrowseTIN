using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        readonly Timer skyTimer=new Timer{Interval=100};
        bool skyActive;
        bool ShowSky
        {
            get{return skyActive && !closing && Visible && Animated && active!=null && active.Home &&
                prefs.LiveSky && (prefs.Wallpaper==1 || prefs.Wallpaper==2) && !CompactHome;}
        }
        Rectangle SkyRegion()
        {
            return new Rectangle(W*7/10,Header+100,W*3/10,Math.Min(140,(H-Header)/5));
        }
        void InitSky()
        {
            Activated+=delegate{skyActive=true;if(ShowSky)Invalidate();};
            Deactivate+=delegate{skyActive=false;if(!closing)skyTimer.Stop();};
            skyTimer.Tick+=delegate{
                if(!ShowSky){skyTimer.Stop();return;}
                var a=SkyRegion();
                Invalidate(new Rectangle(Px(a.X),Px(a.Y),Px(a.Width),Px(a.Height)));
            };
        }
        void DrawSky(Graphics g)
        {
            Rectangle a=SkyRegion();
            double t=clock.ElapsedMilliseconds*.001;
            using(var light=new SolidBrush(Color.White))
            for(int i=0;i<25;i++)
            {
                double k=t*(.14+.03*(i%5))+i*13.13;
                float x=a.X+10+(a.Width-20)*((i*53%97)/97f)+6*(float)Math.Sin(k);
                float y=a.Y+12+(a.Height-24)*((i*73%89)/89f)+8*(float)Math.Cos(k*.83);
                float r=1.2f+(i%3)*.7f;
                light.Color=Color.FromArgb((int)(95+88*Math.Cos(k*1.3)),prefs.Wallpaper==2?Color.PeachPuff:Color.LightCyan);
                g.FillEllipse(light,x,y,r,r);
            }
        }
        string WallpaperFile(Guid id){return Path.Combine(root,"wall-"+id.ToString("N")+".jpg");}
        static Bitmap LoadBackground(string file,bool cache)
        {
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length<16 || stream.Length>12*1024*1024)throw new InvalidDataException();
                using(var img=Image.FromStream(stream,false,false))
                {
                    if((img.RawFormat.Guid!=ImageFormat.Jpeg.Guid && img.RawFormat.Guid!=ImageFormat.Png.Guid)
                        || (long)img.Width*img.Height>(cache?2400000:32000000)
                        || img.Width>16000 || img.Height>16000)throw new InvalidDataException();
                    if(!cache && Array.IndexOf(img.PropertyIdList,274)>=0)
                    {
                        int orientation=img.GetPropertyItem(274).Value[0];
                        int[] transforms={0,0,4,2,6,5,1,7,3};
                        if(orientation<=8)img.RotateFlip((RotateFlipType)transforms[orientation]);
                    }
                    double ratio=Math.Min(1,Math.Min(1920d/img.Width,1200d/img.Height));
                    var copy=new Bitmap(Math.Max(1,(int)(img.Width*ratio)),Math.Max(1,(int)(img.Height*ratio)),PixelFormat.Format32bppPArgb);
                    try
                    {
                        using(var g=Graphics.FromImage(copy))
                        {
                            g.Clear(Color.FromArgb(11,16,27));
                            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            g.DrawImage(img,0,0,copy.Width,copy.Height);
                        }
                        return copy;
                    }
                    catch {copy.Dispose();throw;}
                }
            }
        }
        Bitmap ReadWallpaper()
        {
            try{return LoadBackground(WallpaperFile(prefs.WallpaperId),true);}
            catch(Exception){return Landscape(1,1000,600);}
        }
        async void ChooseWallpaper()
        {
            if(importing || closing || privateSession || readOnly)return;
            string path;
            using(var dialog=new OpenFileDialog{Title=L.T("Мой фон"),Filter="PNG, JPEG|*.png;*.jpg;*.jpeg",RestoreDirectory=true,CheckFileExists=true})
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                path=dialog.FileName;
            }
            importing=true;
            try
            {
                if(!Path.IsPathRooted(path) || path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)
                    throw new IOException();
                var id=Guid.NewGuid();
                var jpeg=await Task.Run(delegate{
                    using(var bitmap=LoadBackground(path,false))
                    using(var buffer=new MemoryStream())
                    {bitmap.Save(buffer,ImageFormat.Jpeg);return buffer.ToArray();}
                });
                if(closing || IsDisposed)return;
                Directory.CreateDirectory(root);
                using(var output=new FileStream(WallpaperFile(id),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    output.Write(jpeg,0,jpeg.Length);
                prefs.WallpaperId=id;prefs.Wallpaper=3;
                DropWallpaper();Changed();
                if(!active.Home)NewTab(null);
                Invalidate(true);
            }
            catch(Exception){if(!closing)Notice(L.T("Выберите локальный PNG или JPEG до 12 МиБ и 32 Мп."));}
            finally{importing=false;}
        }
    }
}
