using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using AlisGames.Core;

namespace AlisGames;

public sealed class TripleBoard : Control
{
    private static readonly int[] Icons=[46,18,30,41,47,21,53,61,4,59,26,38,7,32,55,45,50,43,28,16,58,57,9,49,52,31,19,35,48,54,67,68,69,70,71,72,73,74,75,76,77,78,79,80,81];
    private static readonly IBrush Paper=Brush.Parse("#FFF9E9"), Edge=Brush.Parse("#D6A985"),
        Dim=Brush.Parse("#94201941"), Shadow=Brush.Parse("#780D1430"), Tray=Brush.Parse("#14374F"),
        Hole=Brush.Parse("#0E263F"), Light=Brush.Parse("#FFF0A3");
    private static readonly Geometry Glint=Geometry.Parse("M0 -10 Q1 -1 8 0 Q1 1 0 10 Q-1 1 -8 0 Q-1 -1 0 -10");
    private static readonly IBrush Stars=Brush.Parse("#8395FCDE"), Dust=Brush.Parse("#60BEE5FF");
    private static readonly Pen SlotRim=new(Brush.Parse("#557FDFCF"),2);
    private static readonly Pen Rim=new(Brush.Parse("#58BDBA"),3), Outline=new(Brushes.White,2);
    public Triples Game { get; set; }=null!;
    public event Action<int>? Pick;
    public event Action? Finished;
    private readonly DispatcherTimer timer=new(){ Interval=TimeSpan.FromMilliseconds(16) };
    public bool Busy=>timer.IsEnabled;
    private readonly DispatcherTimer idle=new();
    public int[] HintCards { get; private set; }=[];
    private long start;
    private int duration;
    private int[] before=[], initialFaces=[], flight=[], grouped=[];
    private bool circle;

    public TripleBoard()
    {
        idle.Tick+=(_,_)=>{
            if(HintCards.Length==0)
            {
                HintCards=Game.FindHint();
                if(HintCards.Length==0) { idle.Stop(); return; }
                idle.Interval=TimeSpan.FromMilliseconds(50);
            }
            InvalidateVisual();
        };
        timer.Tick+=(_,_)=>{
            if(Environment.TickCount64-start>=duration)
            {
                timer.Stop();
                ResetHint();
                Finished?.Invoke();
            }
            InvalidateVisual();
        };
        AttachedToVisualTree+=(_,_)=>ResetHint();
        DetachedFromVisualTree+=(_,_)=>{ timer.Stop(); ResetHint(false); };
    }

    public void ResetHint(bool resume=true)
    {
        idle.Stop();
        HintCards=[];
        InvalidateVisual();
        if(!resume || Busy || Game==null || Game.Won || Game.Full || !IsEffectivelyEnabled) return;
        idle.Interval=TimeSpan.FromSeconds(10);
        idle.Start();
    }

    public void CaptureCards()
    {
        before=Enumerable.Range(0,Game.Count).Select(Game.Place).ToArray();
        initialFaces=Enumerable.Range(0,Game.Count).Select(Game.Face).ToArray();
    }

    public void Animate(bool spin=false,int picked=-1)
    {
        ResetHint(false);
        circle=spin;
        flight=Enumerable.Range(0,Game.Count).ToArray();
        if(spin)
        {
            var groups=flight.Where(i=>before[i]==Triples.Pile).GroupBy(i=>initialFaces[i])
                .ToDictionary(g=>g.Key,g=>new System.Collections.Generic.Queue<int>(g));
            foreach(int i in Enumerable.Range(0,Game.Count))
                if(Game.Place(i)==Triples.Pile) flight[i]=groups[Game.Face(i)].Dequeue();
        }
        grouped=Enumerable.Range(0,Game.Count).Select(Game.Place).ToArray();
        if(Game.Match.Length==3 && picked>=0)
        {
            int slot=before[Game.Match[1]]+1;
            for(int i=0;i<Game.Count;i++)
                if(before[i] is >=1 and <=7) grouped[i]=before[i]+(before[i]>=slot ? 1 : 0);
            grouped[picked]=slot;
        }
        duration=spin ? 750 : Game.Match.Length==3 ? 590 : 240;
        start=Environment.TickCount64;
        timer.Start();
        InvalidateVisual();
    }

    private Point Center(int i,int place)
    {
        if(place==Triples.Pile)
        {
            var p=Game.Position(i);
            double step=Game.Level<15 ? 64 : Game.Level<24 ? 55 : 50;
            return new(360+(p.X-6)*step,355+(p.Y-6)*step);
        }
        if(place>=Triples.Reserve)
        {
            int depth=(place-Triples.Reserve)/3;
            double shift=Math.Min(4,depth);
            return new(217+143*((place-Triples.Reserve)%3)+10*shift,791-7*shift);
        }
        return new(60+(place-1)*100,915);
    }
    private double SizeOf(int place)=>place!=0 ? 91 : Game.Level<15 ? 125 : Game.Level<24 ? 107 : 97;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(Game==null || Busy || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var p=e.GetPosition(this);
        for(int i=Game.Count-1;i>=0;i--)
        {
            int place=Game.Place(i);
            if(place!=0 && place<Triples.Reserve || !Game.Exposed(i)) continue;
            var delta=p-Center(i,place);
            if(Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y))>SizeOf(place)/2) continue;
            e.Handled=true;
            Pick?.Invoke(i);
            return;
        }
    }

    private static void Card(DrawingContext c,int face,Point center,double size,bool dark)
    {
        if(size<1) return;
        using var transform=c.PushTransform(Matrix.CreateScale(size/100,size/100)*Matrix.CreateTranslation(center.X,center.Y));
        c.DrawRectangle(Shadow,null,new Rect(-49,-43,100,102),14,14);
        c.DrawRectangle(Edge,null,new Rect(-49,-48,98,102),13,13);
        c.DrawRectangle(Paper,Outline,new Rect(-48,-49,96,96),12,12);
        using(var icon=c.PushTransform(Matrix.CreateScale(.92,.92)*Matrix.CreateTranslation(-46,-47)))
            MagicArt.Draw(c,Icons[face],false);
        if(dark) c.DrawRectangle(Dim,null,new Rect(-50,-50,100,104),13,13);
    }

    private static Point Mix(Point a,Point b,double t)=>a+(b-a)*t;
    public override void Render(DrawingContext c)
    {
        if(Game==null)
        {
            for(int i=0;i<3;i++)
            {
                var p=new Point(66+104*i,i==1 ? 74 : 103);
                using var tilt=c.PushTransform(Matrix.CreateTranslation(-p.X,-p.Y)*Matrix.CreateRotation((i-1)*.19)*Matrix.CreateTranslation(p.X,p.Y));
                Card(c,0,p,114,false);
            }
            return;
        }
        for(int i=0;i<56;i++)
        {
            double x=14+i*173%690, y=14+i*i*23%701;
            if(i%5==0)
            {
                using var star=c.PushTransform(Matrix.CreateTranslation(x,y));
                c.DrawGeometry(Stars,null,Glint);
            }
            else c.DrawEllipse(Dust,null,new Point(x,y),2,2);
        }
        c.DrawRectangle(Tray,Rim,new Rect(3,855,714,121),26,26);
        for(int i=1;i<=7;i++)
            c.DrawRectangle(Hole,null,new Rect(14+100*(i-1),869,92,94),13,13);
        for(int i=0;i<3;i++)
            c.DrawRectangle(Shadow,SlotRim,new Rect(171+143*i,745,92,93),14,14);

        double elapsed=Environment.TickCount64-start;
        double t=Busy ? Math.Clamp(elapsed/duration,0,1) : 1;
        double slide=1-Math.Pow(1-Math.Min(1,elapsed/240),3);
        var ids=Enumerable.Range(0,Game.Count).Where(i=>Game.Place(i)!=Triples.Removed ||
            Busy && Game.Match.Contains(i)).OrderBy(i=>Busy && !circle && before[i]!=grouped[i] ? 10000 : Game.Place(i));
        foreach(int i in ids)
        {
            int dest=Game.Place(i);
            bool dark=(dest==0 || dest>=Triples.Reserve) && !Game.Exposed(i);
            Point p=Center(i,dest);
            double size=SizeOf(dest);
            if(Busy && circle && dest==0)
            {
                double w=Math.Sin(Math.PI*t);
                double angle=2*Math.PI*(t+i/(double)Game.Count);
                var orbit=new Point(360+235*Math.Cos(angle),355+230*Math.Sin(angle));
                p=Mix(Mix(Center(flight[i],0),p,t),orbit,w);
                size*=1-.42*w;
            }
            else if(Busy && !circle)
            {
                int stop=grouped[i];
                p=Mix(Center(i,before[i]),Center(i,stop),slide);
                size=SizeOf(before[i])+(SizeOf(stop)-SizeOf(before[i]))*slide;
                if(before[i]!=stop) p=p.WithY(p.Y-42*Math.Sin(Math.PI*slide));
                if(dest==Triples.Removed)
                {
                    double pop=Math.Clamp((elapsed-240)/240,0,1);
                    size*=1+.22*Math.Sin(2*Math.PI*pop)-pop*pop;
                    if(pop>0)
                        for(int j=0;j<8;j++)
                        {
                            double a=j*Math.PI/4;
                            c.DrawEllipse(Light,null,p+new Vector(Math.Cos(a),Math.Sin(a))*(30+42*pop),7*(1-pop),7*(1-pop));
                        }
                }
                else if(stop!=dest) p=Mix(p,Center(i,dest),Math.Clamp((elapsed-430)/160,0,1));
            }
            Card(c,Game.Face(i),p,size,dark);
            if(HintCards.Contains(i))
            {
                double pulse=.5+.5*Math.Sin(elapsed*.007);
                var bounds=new Rect(p.X-size*.45,p.Y-size*.46,size*.9,size*.92);
                using var glow=c.PushOpacity(.68+.32*pulse);
                c.DrawRectangle(null,new Pen(HintCards.Length==1 ? Brushes.Teal : Brushes.DarkOrange,10+4*pulse),bounds,12,12);
                c.DrawRectangle(null,new Pen(HintCards.Length==1 ? Brushes.Aquamarine : Brushes.Yellow,6+3*pulse),bounds,12,12);
                using var mark=c.PushTransform(Matrix.CreateScale(1.1+pulse*.5,1.1+pulse*.5)*
                    Matrix.CreateTranslation(bounds.Right-9,bounds.Top+9));
                c.DrawGeometry(Brushes.White,null,Glint);
            }
            if(!dark && dest>=Triples.Reserve+3)
            {
                int depth=1+(dest-Triples.Reserve)/3;
                var label=new FormattedText(depth.ToString(),System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),23,Brushes.White);
                var badge=p+new Vector(35,34);
                c.DrawEllipse(Tray,Outline,badge,19,19);
                c.DrawText(label,badge-new Vector(label.Width/2,label.Height/2));
            }
        }
    }
}
