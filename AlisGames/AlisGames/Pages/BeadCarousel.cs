using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace AlisGames;

public sealed partial class BeadBoard
{
    private static LinearGradientBrush Finish(string top,string middle,string bottom)=>new()
    {
        StartPoint=new RelativePoint(0,0,RelativeUnit.Relative),
        EndPoint=new RelativePoint(0,1,RelativeUnit.Relative),
        GradientStops=new GradientStops {new(Color.Parse(top),0),new(Color.Parse(middle),.48),new(Color.Parse(bottom),1)}
    };
    private static readonly IBrush Brass=Finish("#FFF7BD","#FFBD43","#A34B1A"),
        Wood=Finish("#DA7950","#91393C","#481932"), Lining=Finish("#160C2B","#53265F","#AA4B74"),
        Copper=Brush.Parse("#91401F"), Frost=Brush.Parse("#58FFFFFF"), Glass=Brush.Parse("#8FFFFFFF");
    private static readonly Pen Trim=new(Brass,5){LineJoin=PenLineJoin.Round};
    private static readonly Geometry Facets=Geometry.Parse("M-40 0 L-4 -22 0 -42Z M0 -42 L21 -12 40 0Z M40 0 L0 42 13 14Z M0 42 L-18 12 -40 0Z"),
        Star=Geometry.Parse("M0 -10 Q1 -1 8 0 Q1 1 0 10 Q-1 1 -8 0 Q-1 -1 0 -10Z"),
        Body=Geometry.Parse("M-82 -12 L82 -12 95 40 88 107 Q0 125 -88 107 L-95 40Z"),
        Well=Geometry.Parse("M-78 -6 L78 -6 90 43 Q0 57 -90 43Z"),
        Lip=Geometry.Parse("M-94 41 Q0 57 94 41 L92 57 Q0 74 -92 57Z"),
        Clasp=Geometry.Parse("M-20 55 L20 55 17 84 0 95 -17 84Z"),
        Chevron=Geometry.Parse("M-6 -14 L7 0 -6 14");
    private static void Glimmer(DrawingContext c,Point p,double size,IBrush brush)
    {
        using var tr=c.PushTransform(Matrix.CreateScale(size/10,size/10)*Matrix.CreateTranslation(p.X,p.Y));
        c.DrawGeometry(brush,null,Star);
    }

    private static readonly Geometry Scrollwork=Geometry.Parse(
        "M28 98 C56 106 67 70 47 74 C30 77 48 97 52 82 M48 102 Q34 100 27 85 M46 -91 Q66 -102 67 -80 Q54 -84 60 -90 M48 -29 Q68 -22 68 -45 Q53 -41 60 -35");
    private static readonly Pen Filigree=new(Brass,2.7){LineCap=PenLineCap.Round};
    private const int Pitch=204, Duration=590;
    private int first;
    private double scroll, grabOffset;
    private Point down;
    private IPointer? pointer;
    private bool dragging;
    private int Wrap(int i)=>(i%Game.Boxes.Count+Game.Boxes.Count)%Game.Boxes.Count;
    private bool VisibleBox(int index)=>Wrap(index-first)<3;
    private Point Box(int i)=>new(156+Pitch*Wrap(i-first),707);
    public void ResetScroll() { first=0; scroll=0; InvalidateVisual(); }
    private void InitCarousel()
    {
        var idle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(55)};
        idle.Tick+=(_,_)=>{
            if(Busy || !IsEffectivelyEnabled || !IsEffectivelyVisible) return;
            if(pointer==null && scroll!=0) scroll=Math.Abs(scroll)<1 ? 0 : scroll*.62;
            InvalidateVisual();
        };
        AttachedToVisualTree+=(_,_)=>idle.Start();
        DetachedFromVisualTree+=(_,_)=>{ timer.Stop(); idle.Stop(); pointer?.Capture(null); };
    }
    private void Shift(int delta)
    {
        first=Wrap(first+delta);
        scroll=Math.Clamp(scroll+delta*Pitch,-3*Pitch,3*Pitch);
        InvalidateVisual();
    }
    private void BeginScroll(PointerPressedEventArgs e,Point p)
    {
        if(p.Y<551 || p.Y>863) return;
        e.Handled=true;
        if(p.X<55 || p.X>665) { Shift(p.X<55 ? -3 : 3); return; }
        pointer=e.Pointer;
        pointer.Capture(this);
        down=p;
        dragging=false;
        grabOffset=scroll;
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if(Busy || pointer!=null || e.GetPosition(this).Y<498) return;
        var delta=e.Delta.Y!=0 ? e.Delta.Y : -e.Delta.X;
        if(delta!=0) Shift(delta>0 ? -1 : 1);
        e.Handled=true;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if(e.Pointer!=pointer) return;
        var d=e.GetPosition(this)-down;
        dragging|=Math.Abs(d.X)>12 || Math.Abs(d.Y)>14;
        if(dragging) { scroll=grabOffset+d.X; InvalidateVisual(); }
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        pointer=null;
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if(e.Pointer!=pointer) return;
        var d=e.GetPosition(this)-down;
        pointer.Capture(null);
        if(dragging || Math.Abs(d.X)>12 || Math.Abs(d.Y)>14)
        {
            scroll=grabOffset+d.X;
            int steps=(int)Math.Round(scroll/Pitch);
            if(steps==0 && Math.Abs(scroll)>44) steps=Math.Sign(scroll);
            Shift(-steps);
            return;
        }
        int col=(int)Math.Floor((down.X-54-grabOffset)/Pitch);
        if(Math.Abs(down.Y-707)<127) Pick?.Invoke(Wrap(first+col));
    }
    private void Chest(DrawingContext c,int i,Point center)
    {
        using var move=c.PushTransform(Matrix.CreateTranslation(center.X,center.Y));
        int id=Game.Boxes[i], count=Game.Stock(i)-(Busy && returning && i==box ? 1 : 0);
        c.DrawEllipse(Ink,null,new Point(0,108),96,20);
        // Raised lid with a velvet inset and the matching gemstone.
        foreach(int x in new[]{-68,68}) c.DrawEllipse(Brass,null,new Point(x,111),13,9);
        c.DrawRectangle(Wood,Trim,new Rect(-82,-119,164,116),24,24);
        c.DrawRectangle(Lining,new Pen(Copper,4),new Rect(-71,-108,142,96),17,17);
        c.DrawRectangle(null,new Pen(Gold,1.5),new Rect(-74,-111,148,102),20,20);
        c.DrawEllipse(Ink,new Pen(Brass,3),new Point(0,-62),44,44);
        foreach(int x in new[]{-57,57})
        {
            Glimmer(c,new Point(x,-62),10,Gold);
            c.DrawRectangle(Brass,null,new Rect(x-12,-19,24,14),4,4);
        }
        Jewel(c,id,new Point(0,-62),36);
        c.DrawGeometry(Wood,Trim,Body);
        c.DrawGeometry(Ink,Trim,Well);
        for(int k=0;k<2;k++)
        {
            int x=k==0 ? -71 : 71;
            c.DrawRectangle(Brass,null,new Rect(x-6,49,12,61),4,4);
            c.DrawEllipse(Ink,null,new Point(x,89),3,3);
        }
        if(count>0)
        {
            // Several rows depict the contents, the tag shows the playable stock.
            int pieces=Math.Min(14,4+3*count);
            for(int k=0;k<pieces;k++)
            {
                int row=k/5, n=Math.Min(5,pieces-5*row);
                var p=new Point((k%5-(n-1)*.5)*32,5+row*17+3*Math.Sin(k*4+i));
                Jewel(c,id,p,18);
            }
        }
        c.DrawGeometry(Brass,new Pen(Copper,2),Lip);
        foreach(int side in new[]{-1,1})
        {
            using var flip=c.PushTransform(Matrix.CreateScale(side,1));
            c.DrawGeometry(null,Filigree,Scrollwork);
            c.DrawLine(new Pen(Gold,2),new Point(7,55),new Point(85,48));
            c.DrawEllipse(Brass,null,new Point(71,87),6,6);
            c.DrawEllipse(Mint,null,new Point(71,87),3,3);
            for(int k=0;k<5;k++)
                c.DrawEllipse(Gold,null,new Point(24+13*k,58-k*1.5),2,2);
        }
        c.DrawGeometry(Brass,new Pen(Copper,3),Clasp);
        c.DrawEllipse(null,new Pen(Gold,2),new Point(0,70),10,10);
        c.DrawEllipse(Ink,null,new Point(0,70),6,6);
        c.DrawLine(new Pen(Ink,6),new Point(0,70),new Point(0,82));
        c.DrawEllipse(Ink,Trim,new Point(67,94),25,25);
        Label(c,count.ToString(),67,94,29,count==0 ? Frost : Gold);
        double pulse=Math.Sin(Environment.TickCount64*.003+i*4);
        if(count>0 && pulse>.55) Glimmer(c,new Point(-16,-79),32*(pulse-.55),Brushes.White);
    }
    private void DrawCarousel(DrawingContext c)
    {
        c.DrawRectangle(Panel,Edge,new Rect(3,498,714,410),30,30);
        Label(c,"Шкатулки",360,536,32,Gold);
        using(c.PushClip(new Rect(54,563,612,288)))
        {
            int skip=(int)Math.Round(-scroll/Pitch);
            for(int k=skip-1;k<=skip+3;k++)
            {
                double x=156+k*Pitch+scroll;
                if(x>760 || x< -40) continue;
                Chest(c,Wrap(first+k),new Point(x,707));
            }
        }
        for(int side=-1;side<=1;side+=2)
        {
            using var tr=c.PushTransform(Matrix.CreateScale(side,1)*Matrix.CreateTranslation(360+side*328,708));
            c.DrawEllipse(Velvet,Edge,default,23,36);
            c.DrawGeometry(null,new Pen(Gold,6){LineJoin=PenLineJoin.Round},Chevron);
        }
        for(int k=0;k<Game.Boxes.Count;k++)
        {
            double x=360+24*(k-(Game.Boxes.Count-1)*.5);
            int r=VisibleBox(k) ? 7 : 4;
            c.DrawEllipse(VisibleBox(k) ? Gold : Frost,null,new Point(x,871),r,r);
        }
    }
    private Point Flight(double t)
    {
        var a=Box(box);
        int row=position/Game.Length;
        var end=OnRow(Game.Length-.5,row,Player);
        double u=Math.Min(1,t/.56);
        return t<.56 ? new Point(a.X+(end.X-a.X)*u*(2-u),a.Y+(end.Y-a.Y)*u-94*Math.Sin(u*Math.PI))
            : OnRow(position%Game.Length+(Game.Length-.5-position%Game.Length)*Math.Pow((1-t)/.44,2),row,Player);
    }
    private void DrawFlight(DrawingContext c)
    {
        double progress=Math.Clamp((Environment.TickCount64-start)/(double)Duration,0,1);
        double t=returning ? 1-progress : progress;
        var p=Flight(t);
        for(int j=1;j<=9;j++)
        {
            double trail=progress-j*.016;
            if(trail<0) break;
            var q=Flight(returning ? 1-trail : trail);
            Glimmer(c,new Point(q.X+9*Math.Sin(j*3.8),q.Y+10*Math.Cos(j*2)),11-j,j%2==0 ? Mint : Gold);
        }
        double radius=19+(Radius-19)*t+17*Math.Sin(Math.PI*t);
        using(c.PushTransform(Matrix.CreateTranslation(-p.X,-p.Y)*Matrix.CreateRotation(.48*Math.Sin(t*Math.Tau))*Matrix.CreateTranslation(p.X,p.Y)))
            Jewel(c,Game.Boxes[box],p,radius);
        if(progress<.8) return;
        double burst=(progress-.8)*5;
        for(int i=0;i<8;i++)
        {
            double angle=i*Math.PI/4, r=radius+burst*24;
            Glimmer(c,new Point(p.X+r*Math.Cos(angle),p.Y+r*Math.Sin(angle)),10*(1-burst),Gold);
        }
    }
}
