using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using AlisGames.Core;

namespace AlisGames;

public sealed class BeadCover : Control
{
    public override void Render(DrawingContext c)
    {
        using var scale=c.PushTransform(Matrix.CreateScale(.47,.47));
        using var shift=c.PushTransform(Matrix.CreateTranslation(0,34));
        BeadBoard.Thread(c,0);
        int[] gems=[1,19,4,31,8,31,4,19,1];
        for(int i=0;i<gems.Length;i++) BeadBoard.Jewel(c,gems[i],BeadBoard.Slot(i,gems.Length,0),37);
    }
}

public sealed partial class BeadBoard : Control
{
    public Beads Game {get;set;}=null!;
    public event Action<int>? Pick;
    public event Action? Finished;
    private static readonly IBrush Gold=Brush.Parse("#FFE29B"), Ink=Brush.Parse("#271633"),
        Panel=Finish("#593259","#331E47","#211635"), Velvet=Brush.Parse("#492955"), Mint=Brush.Parse("#94FFE0");
    private static readonly Pen Edge=new(Brush.Parse("#CA8D77"),2), ThreadPen=new(Gold,4);
    private static readonly Geometry Cord=Geometry.Parse("M33 64 Q360 322 687 64");
    private static readonly Geometry[] Cuts=[
        Geometry.Parse("M0 -38 A38 38 0 1 1 -0.01 -38Z"),
        Geometry.Parse("M0 36 C-11 26 -49 2 -36 -23 Q-21 -46 0 -24 Q21 -46 36 -23 C49 2 11 26 0 36Z"),
        Geometry.Parse("M0 -42 L38 0 0 42 -38 0 Z"),
        Geometry.Parse("M0 -42 L12 -16 41 -13 20 7 25 36 0 22 -25 36 -20 7 -41 -13 -12 -16 Z"),
        Geometry.Parse("M-16 -34 L16 -34 36 -14 36 14 16 34 -16 34 -36 14 -36 -14Z")];
    private static readonly IBrush[] Paint=Array.ConvertAll(
        new[]{"#FF386B","#28DEDE","#FF993A","#9575FF","#65E86B","#3685FF","#FF65DD","#FFDE52"},
        hex=> (IBrush)new RadialGradientBrush{
            GradientOrigin=new RelativePoint(.31,.22,RelativeUnit.Relative),
            GradientStops=new GradientStops {new(Colors.White,0),new(Color.Parse(hex),.42),
                new(Color.Parse(hex),.59),new(Color.Parse("#481348"),.94),new(Color.Parse(hex),1)}});
    private static readonly Geometry Sheen=Geometry.Parse("M-34 -5 Q-29 -37 5 -32 Q-13 -26 -18 -10 Z"),
        Reflex=Geometry.Parse("M-23 20 Q9 34 30 5 Q21 43 -23 20Z"),
        LowerCuts=Geometry.Parse("M-40 0 L-15 10 0 40 Z M40 0 L18 -13 15 11 Z M-20 -18 L-15 9 -40 0 Z M0 40 L16 10 0 15 Z");
    private static readonly IBrush ShadowCut=Brush.Parse("#550F0B40");
    private static readonly Pen Rim=new(Gold,2.4){LineJoin=PenLineJoin.Round};
    internal static void Jewel(DrawingContext c,int id,Point center,double radius)
    {
        using var move=c.PushTransform(Matrix.CreateScale(radius/40,radius/40)*Matrix.CreateTranslation(center.X,center.Y));
        var shape=Cuts[id/8];
        using(c.PushTransform(Matrix.CreateTranslation(0,4))) c.DrawGeometry(Ink,new Pen(Ink,4),shape);
        c.DrawGeometry(Paint[id%8],Rim,shape);
        if(radius<19)
        {
            c.DrawEllipse(Brushes.White,null,new Point(-11,-14),7,5);
            return;
        }
        using(c.PushGeometryClip(shape))
        {
            if(id>=16)
            {
                c.DrawGeometry(Frost,null,Facets);
                c.DrawGeometry(ShadowCut,null,LowerCuts);
            }
            else
            {
                c.DrawGeometry(Glass,null,Sheen);
                c.DrawGeometry(Frost,null,Reflex);
            }
            c.DrawEllipse(Frost,null,new Point(-6,-21),23,9);
            c.DrawEllipse(Glass,null,new Point(9,25),16,4);
        }
        if(id>=16)
        {
            using var small=c.PushTransform(Matrix.CreateScale(.66,.66));
            using var fade=c.PushOpacity(.42);
            c.DrawGeometry(null,new Pen(Brushes.White,3),shape);
        }
        c.DrawEllipse(Brushes.White,null,new Point(-11,-14),5,4);
        c.DrawEllipse(Brushes.White,null,new Point(-4,-19),2,2);
    }
    internal static Point Slot(double i,int n,int y)
    {
        double t=(i+.5)/n;
        return new Point(33+654*t,y+64+516*t*(1-t));
    }
    internal static void Thread(DrawingContext c,int y)
    {
        using var shift=c.PushTransform(Matrix.CreateTranslation(0,y));
        c.DrawGeometry(null,new Pen(Ink,10),Cord);
        c.DrawGeometry(null,new Pen(Copper,8),Cord);
        c.DrawGeometry(null,ThreadPen,Cord);
        for(int i=1;i<55;i++)
        {
            var p=Slot(i-.5,55,0);
            c.DrawEllipse(Gold,null,p,3.7,3.7);
            c.DrawEllipse(Brushes.White,null,new Point(p.X-1,p.Y-1),1.3,1.3);
        }
        foreach(int x in new[]{33,687})
        {
            c.DrawEllipse(Ink,new Pen(Brass,6),new Point(x,64),13,13);
            c.DrawEllipse(Brass,null,new Point(x,48),6,6);
            c.DrawEllipse(Brass,null,new Point(x,83),4,5);
            c.DrawEllipse(Mint,new Pen(Gold,2),new Point(x,94),5,7);
            Glimmer(c,new Point(x-4,54),7,Brushes.White);
            c.DrawEllipse(Mint,null,new Point(x,64),5,5);
        }
    }
    private static void Label(DrawingContext c,string s,double x,double y,int size,IBrush brush)
    {
        var text=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),size,brush);
        c.DrawText(text,new Point(x-text.Width/2,y-text.Height/2));
    }
    private const int Player=247;
    private double Radius=>Math.Min(Game.Threads switch {1=>42,2=>32,_=>23},290d/Game.Length);
    private double Spacing=>Game.Threads==2 ? 72 : Game.Threads==3 ? 51 : 41;
    private Point OnRow(double index,int row,int y)
    {
        if(Game.Threads==1) return Slot(index,Game.Length,y);
        double pad=(Radius+16)/654;
        double t=pad+Math.Clamp(index/(Game.Length-1),0,1)*(1-2*pad);
        if(index>Game.Length-1) t+=2*pad*(index-Game.Length+1);
        return new Point(33+654*t,y+72+row*Spacing+(Game.Threads==2 ? 185 : Game.Threads==3 ? 112 : 64)*t*(1-t));
    }
    private Point BeadPoint(int index,int y)=>OnRow(index%Game.Length,index/Game.Length,y);

    private void Strings(DrawingContext c,int y)
    {
        if(Game.Threads==1) { Thread(c,y); return; }
        int active=Math.Min(Game.Threads-1,Game.Strand.Count/Game.Length);
        foreach(int x in new[]{33,687})
        {
            c.DrawRectangle(Brass,null,new Rect(x-7,y+55,14,24+(Game.Threads-1)*Spacing),7,7);
            Glimmer(c,new Point(x,y+48),9,Gold);
        }
        for(int row=0;row<Game.Threads;row++)
        {
            var a=new Point(33,y+72+row*Spacing);
            var b=new Point(687,a.Y);
            using(c.PushTransform(Matrix.CreateScale(1,(Game.Threads==2 ? 185 : Game.Threads==3 ? 112 : 64)/516d)*
                Matrix.CreateTranslation(0,a.Y-64*(Game.Threads==2 ? 185 : Game.Threads==3 ? 112 : 64)/516d)))
            {
                c.DrawGeometry(null,new Pen(Copper,18),Cord);
                c.DrawGeometry(null,new Pen(Gold,9),Cord);
            }
            for(int k=1;k<Game.Length;k++)
            {
                var link=OnRow(k-.5,row,y);
                c.DrawEllipse(Brass,null,link,3.5,3.5);
                c.DrawEllipse(Brushes.White,null,new Point(link.X-1,link.Y-1),1.4,1.4);
            }
            foreach(var p in new[]{a,b})
            {
                c.DrawEllipse(Ink,new Pen(Brass,4),p,12,12);
                c.DrawEllipse(row==active ? Mint : Gold,null,p,7,7);
                if(row==active) c.DrawEllipse(null,new Pen(Mint,2),p,16,16);
            }
        }
    }
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    public bool Busy=>timer.IsEnabled;
    private long start;
    private int box,position;
    private bool returning;
    public BeadBoard()
    {
        timer.Tick+=(_,_)=>{
            if(Environment.TickCount64-start>=Duration) { timer.Stop(); Finished?.Invoke(); }
            InvalidateVisual();
        };
        InitCarousel();
    }
    public void Animate(int index,bool undo)
    {
        if(!VisibleBox(index)) first=index;
        scroll=0;
        box=index;
        returning=undo;
        position=Game.Strand.Count-(undo ? 0 : 1);
        start=Environment.TickCount64;
        timer.Start();
        InvalidateVisual();
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(pointer!=null || Busy || Game.Won || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var p=e.GetPosition(this);
        int last=Game.Strand.Count-1;
        var distance=p-BeadPoint(last,Player);
        if(last>=0 && Math.Sqrt(distance.X*distance.X+distance.Y*distance.Y)<=Radius+6)
        {
            e.Handled=true;
            Pick?.Invoke(-1);
            return;
        }
        BeginScroll(e,p);
    }
    public override void Render(DrawingContext c)
    {
        if(Game==null) return;
        for(int j=0;j<2;j++)
        {
            int y=j*Player;
            c.DrawRectangle(Panel,Edge,new Rect(3,y+2,714,236),30,30);
            Label(c,j==0 ? "Образец" : "Моё ожерелье",360,y+(Game.Threads==1 ? 36 : 27),31,j==0 ? Gold : Mint);
            Strings(c,y);
            foreach(int x in new[]{190,530}) Glimmer(c,new Point(x,y+36),8,Gold);
            var items=j==0 ? Game.Sample : Game.Strand;
            for(int i=0;i<Game.Count;i++)
            {
                var p=BeadPoint(i,y);
                if(i<items.Count && !(j==1 && Busy && !returning && position==i))
                {
                    if(j==1 && i==items.Count-1 && !Busy)
                        c.DrawEllipse(null,new Pen(Mint,3),p,Radius+4,Radius+4);
                    Jewel(c,items[i],p,Radius);
                    double shine=Math.Max(0,Math.Sin(Environment.TickCount64*.0025-i*2.7-j));
                    if(shine>.87) Glimmer(c,new Point(p.X-Radius*.4,p.Y-Radius*.43),Radius*2.6*(shine-.87),Brushes.White);
                }
                else if(j==1)
                {
                    bool next=i==items.Count;
                    double size=Radius*(next ? .58+.06*Math.Sin(Environment.TickCount64*.007) : .34);
                    c.DrawEllipse(Velvet,new Pen(next ? Mint : Gold,next ? 4 : 2),p,size,size);
                    if(next) Glimmer(c,p,size*.77,Mint);
                }
            }
        }
        DrawCarousel(c);
        if(Busy) DrawFlight(c);
    }
}
