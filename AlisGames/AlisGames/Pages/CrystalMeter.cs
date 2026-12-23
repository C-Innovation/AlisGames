using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AlisGames;

public sealed class CrystalMeter : Control
{
    public double Maximum { get; set; }=1;
    public double Value { get; set; }
    private double phase=1;
    private static readonly IBrush Track=Brush.Parse("#342655");
    private static readonly Pen Border=new(Brush.Parse("#9472C3"),1.5);
    private static readonly IBrush[] Lights=[Brushes.Aqua,Brushes.Gold,Brushes.White,Brushes.HotPink];
    private static readonly Geometry Star=Geometry.Parse("M0 -6 Q1 -1 5 0 Q1 1 0 6 Q-1 1 -5 0 Q-1 -1 0 -6Z");
    private static readonly LinearGradientBrush Spectrum=new()
    {
        StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),
        EndPoint=new RelativePoint(1,0,RelativeUnit.Relative),
        GradientStops=
        {
            new GradientStop(Color.Parse("#9860FF"),0),
            new GradientStop(Color.Parse("#488BFF"),.25),
            new GradientStop(Color.Parse("#1DEBD9"),.52),
            new GradientStop(Color.Parse("#B1F269"),.74),
            new GradientStop(Color.Parse("#FFCC4D"),1)
        }
    };

    public void Animate(double t)
    {
        phase=t;
        InvalidateVisual();
    }

    public override void Render(DrawingContext c)
    {
        double w=Bounds.Width-4,y=Bounds.Height/2;
        if(w<1) return;
        c.DrawRectangle(Track,Border,new Rect(1,y-8,w+2,16),8,8);
        double fill=w*Math.Clamp(Value/Maximum,0,1);
        if(fill<=0) return;
        double end=2+fill;
        using(var clip=c.PushGeometryClip(new RectangleGeometry(new Rect(2,y-7,fill,14),7,7)))
        {
            c.DrawRectangle(Spectrum,null,new Rect(2,y-7,fill,14));
            using var gloss=c.PushOpacity(.3);
            c.DrawRectangle(Brushes.White,null,new Rect(2,y-6,fill,4));
            for(double x=6;x<end;x+=17)
                c.DrawLine(new Pen(Brushes.White,2),new Point(x,y+7),new Point(x+8,y-7));
            if(phase<1)
            {
                double head=phase*(fill+28)-14;
                c.DrawLine(new Pen(Brushes.White,15),new Point(head,y+7),new Point(head+8,y-7));
            }
        }
        double pulse=Math.Sin(Math.PI*phase);
        if(phase>=1) return;
        using var opacity=c.PushOpacity(pulse);
        for(int k=0;k<12;k++)
        {
            double angle=k*2.4;
            double x=Math.Clamp(end+Math.Cos(angle)*(8+phase*30),4,w);
            double dy=Math.Sin(angle)*(5+phase*13);
            double s=.4+.5*(k%3)/2;
            using var transform=c.PushTransform(Matrix.CreateScale(s,s)*Matrix.CreateTranslation(x,y+dy));
            c.DrawGeometry(Lights[k%4],null,Star);
        }
        CrystalCover.Gem(c,7,Math.Clamp(end,9,Math.Max(9,w-5)),y,16+10*pulse);
    }
}
