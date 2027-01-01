using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BrowseTIN
{
    internal sealed partial class Browser
    {
        // Isolate the cost of rebuilding the shell. Reuse one backing surface for both versions.
        internal double PaintSample(Graphics g, Rectangle area, int loops)
        {
            var args=new PaintEventArgs(g,area);
            g.SetClip(area);
            var timer=Stopwatch.StartNew();
            for(int i=0;i<loops;i++)
            {
                var saved=g.Save();
                g.FillRectangle(Brushes.Black,area);
                OnPaint(args);
                g.Restore(saved);
            }
            timer.Stop();
            g.ResetClip();
            return timer.Elapsed.TotalMilliseconds/loops;
        }

        [STAThread]
        static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var browser=new Browser(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"benchmark-profile"),true))
            {
                browser.WindowState=FormWindowState.Normal;
                browser.StartPosition=FormStartPosition.Manual;
                browser.Location=new Point(-12000,-12000);
                browser.ShowInTaskbar=false;
                browser.Size=new Size(browser.Px(1280),browser.Px(830));
                browser.Shown+=delegate {
                    browser.BeginInvoke(new Action(delegate {
                        using(var frame=new Bitmap(browser.Width,browser.Height))
                        using(var g=Graphics.FromImage(frame))
                        {
                            var toolbar=new Rectangle(0,0,frame.Width,browser.Px(Header));
                            var link=new Rectangle(browser.Px(browser.cx-160),browser.Px(browser.quickTop-5),browser.Px(90),browser.Px(90));
                            var bounds=new[]{browser.ClientRectangle,toolbar,link};
                            foreach(var rect in bounds) browser.PaintSample(g,rect,5);
                            foreach(var rect in bounds)
                            {
                                var samples=new double[5];
                                for (int n=0;n<samples.Length;n++) samples[n]=browser.PaintSample(g,rect,40);
                                Array.Sort(samples);
                                Console.WriteLine("{0}x{1}: {2:F3} ms per frame (median of five batches)",rect.Width,rect.Height,samples[2]);
                            }
                        }
                        browser.Close();
                    }));
                };
                Application.Run(browser);
            }
            return 0;
        }
    }
}
