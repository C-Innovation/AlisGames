using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace AlisGames;

public sealed class Celebration : Control
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private long start;
    private string caption="";
    private FormattedText? label;
    private static readonly IBrush[] Colors = [Brushes.Gold, Brushes.Aquamarine, Brushes.HotPink, Brushes.White];

    public Celebration()
    {
        timer.Tick += (_,_) =>
        {
            if (Environment.TickCount64 - start >= 1450) { label = null; timer.Stop(); }
            InvalidateVisual();
        };
    }

    private bool notice;
    public void ShowNotice(string message) => ShowReward(message,true);

    public void ShowReward(string reward,bool isNotice=false)
    {
        notice=isNotice;
        start = Environment.TickCount64;
        caption=reward;
        label = new FormattedText(reward,System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),
            notice ? 17 : 20,notice ? Brushes.White : Brushes.Gold);
        timer.Start();
        InvalidateVisual();
    }

    public override void Render(DrawingContext c)
    {
        if (label == null) return;
        double t = Math.Min(1,(Environment.TickCount64-start)/1450d);
        double x = Bounds.Width/2, y = Bounds.Height*.34;
        using var opacity = c.PushOpacity(Math.Min(1,4*(1-t)));
        for (int i=0; !notice && i<48; i++)
        {
            double a = i * 2.4, r = (1-Math.Pow(1-t,3))*(60+i%9*21);
            var center = new Point(x+Math.Cos(a)*r, y+Math.Sin(a)*r+240*t*t);
            c.DrawEllipse(Colors[i%4], null, center, 3, 3+3*Math.Abs(Math.Sin(i+t*8)));
        }
        y = notice ? Bounds.Height*.65 - 44*(1-Math.Pow(1-t,3)) : y-t*70;
        c.DrawRectangle(Brushes.MidnightBlue,new Pen(Brushes.Gold,2),new Rect(x-label.Width/2-15,y-7,label.Width+30,label.Height+14),16,16);
        Currency.Draw(c,label,caption, new Point(x-label.Width/2,y));
    }
}
