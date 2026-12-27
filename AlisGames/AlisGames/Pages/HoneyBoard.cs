using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using AlisGames.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace AlisGames;

public sealed class HoneyCover : Control
{
    public override void Render(DrawingContext c)
    {
        for(int i=0;i<5;i++)
        {
            var p=new Point(62+54*i,104+(i%2)*30);
            for(int j=0;j<5+i%3*3;j++)
                HoneyBoard.Chip(c,p-new Vector(0,3.8*j),(byte)(j<3 ? 2 : i+1),35);
        }
    }
}

public enum HoneyTool { None, Break, Move }

public sealed class HoneyBoard : Control
{
    public Honeycomb Game {get;set;}=null!;
    public event Action<int,int>? Drop;
    public event Action<int>? Pick;
    public event Action? Finished;
    public HoneyTool Tool {get;private set;}
    public int Selection {get;private set;}=-1;
    public bool Busy=>timer.IsEnabled;
    private static readonly Geometry Hex=Geometry.Parse("M-47 -5 L-27 -39 Q-25 -43 -19 -43 H19 Q25 -43 27 -39 L47 -5 Q50 0 47 5 L27 39 Q25 43 19 43 H-19 Q-25 43 -27 39 L-47 5 Q-50 0 -47 -5Z");
    private static readonly Geometry Lock=Geometry.Parse("M-7 0 V-5 A7 7 0 0 1 7 -5 V0 M-10 0 H10 V13 H-10 Z");
    private static readonly Geometry Heart=Geometry.Parse("M0 16 C-4 12 -18 3 -18 -6 C-18 -16 -6 -20 0 -11 C6 -20 18 -16 18 -6 C18 3 4 12 0 16 Z");
    private static readonly string[] Marks=["","★","◆","","☀","♣","✿","●","✦","▲","✚","■","☾","✖","⬟","✧"];
    private static readonly IBrush[] Tops=new[]{"#383560","#EF416B","#286BEB","#0BBAA4","#FFB42B","#AA53EF","#FB7020","#79BF34","#3FC6F8","#BA784D","#E76DDA","#6177AE","#EEE4C5","#BD272B","#176C47","#7553D8"}.Select(x=>(IBrush)Brush.Parse(x)).ToArray();
    private static readonly IBrush Recess=Brush.Parse("#221F46");
    private static readonly Pen Rim=new(Brush.Parse("#71FFFFFF"),3);
    private static readonly IBrush Ink=Brush.Parse("#45214A");
    private static readonly Dictionary<string,FormattedText> Labels=new();
    private static void Label(DrawingContext c,string value,Point p,double size,IBrush color)
    {
        if(!Labels.TryGetValue(value,out var label))
        {
            label=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),24,Brushes.White);
            if(Labels.Count>=256) Labels.Clear();
            Labels[value]=label;
        }
        label.SetForegroundBrush(color);
        using var pos=c.PushTransform(Matrix.CreateScale(size/24,size/24)*Matrix.CreateTranslation(p.X,p.Y));
        c.DrawText(label,new Point(-label.Width/2,-label.Height/2));
    }

    // Derive the bevel, face, rim and embossed symbol from the same pigment.
    private sealed class Enamel
    {
        public readonly Pen Outline,Highlight,Inset;
        public readonly IBrush Face,Bevel,Light,Shadow;
        public Enamel(Color pigment)
        {
            Color Tone(double v)
            {
                byte Mix(byte b)=>(byte)(v<0 ? b*(1+v) : b+(255-b)*v);
                return Color.FromRgb(Mix(pigment.R),Mix(pigment.G),Mix(pigment.B));
            }
            LinearGradientBrush Finish(double a,double b,double d,double e)=>new()
            {
                StartPoint=new RelativePoint(.30,0,RelativeUnit.Relative),
                EndPoint=new RelativePoint(.62,1,RelativeUnit.Relative),
                GradientStops=new GradientStops {
                    new GradientStop(Tone(a),0),new GradientStop(Tone(b),.34),
                    new GradientStop(Tone(d),.68),new GradientStop(Tone(e),1) }
            };
            Outline=new Pen(new SolidColorBrush(Tone(-.58)),1.8);
            Light=new SolidColorBrush(Tone(.49));
            Shadow=new SolidColorBrush(Tone(-.32));
            Highlight=new Pen(Light,2.1);
            Inset=new Pen(Shadow,1.4);
            Bevel=Finish(.56,.13,-.32,.19);
            Face=Finish(.29,.06,-.06,-.19);
        }
    }
    private static readonly Enamel[] Finishes=Tops.Select(b=>new Enamel(((ISolidColorBrush)b).Color)).ToArray();

    internal static void Chip(DrawingContext c,Point p,byte color,double r,double flip=1,bool top=true)
    {
        var f=Finishes[color];
        using var m=c.PushTransform(Matrix.CreateScale(r/50,r/50)*Matrix.CreateTranslation(p.X,p.Y));
        using var tilt=c.PushTransform(Matrix.CreateScale(1,Math.Max(.12,Math.Abs(flip))));
        using(c.PushTransform(Matrix.CreateTranslation(0,5.4))) c.DrawGeometry(f.Shadow,f.Outline,Hex);
        c.DrawGeometry(top ? f.Bevel : Tops[color],null,Hex);
        c.DrawLine(f.Highlight,new(-19,42),new(19,42));
        if(!top) return;
        using(c.PushTransform(Matrix.CreateScale(.85,.85))) c.DrawGeometry(f.Face,f.Inset,Hex);
        c.DrawLine(f.Highlight,new(-20,-40),new(14,-40));
        c.DrawLine(f.Highlight,new(-43,-3),new(-24,-35));
        if(color==3)
        {
            using(c.PushTransform(Matrix.CreateTranslation(0,2.3))) c.DrawGeometry(f.Shadow,null,Heart);
            c.DrawGeometry(f.Light,null,Heart);
            return;
        }
        Label(c,Marks[color],new(0,2.3),39,f.Shadow);
        Label(c,Marks[color],new(0,0),39,f.Light);
    }

    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    private int step,source=-1,over=-1;
    private long started;
    private double angle,turn;
    private Vector pan,panStart;
    private IPointer? pointer;
    private Point start,mouse;
    private Point? dropOrigin;
    private bool dragged,rotating;
    private byte[][] result=[];
    private double W=>Bounds.Width;
    private double H=>Bounds.Height;
    private double Tray=>Math.Min(99,H*.31);
    private double Floor=>H-Tray;
    private double R=>Math.Clamp(Math.Min(W/10.2,Floor/8.9),17,43);
    private double Gap=>R*.109;
    private double OfferR=>Math.Min(R,Tray*.31);
    private Point Meter=>new(W*.5,12);
    private Point Offer(int i)=>new(W*.5+(i-1)*Math.Min(W*.245,112),Floor+Tray*.63);
    private double Elapsed=>Environment.TickCount64-started;
    private const double ChipDelay=62, PopTime=205;
    private int nextStep;
    private double clearTime;
    private double Duration=>rotating ? 320 : Game.Steps[step] switch {
        { To:-2 }=>clearTime,
        { From:<0 }=>420, { To:<0 }=>520, var s=>290+Math.Min(12,s.Count)*46 };
    private static double Ease(double t)=>t*t*(3-2*t);
    private Vector[] offsets=[];
    private int[] ids=[];
    private double[] depth=[];
    private double centerX,centerY,extentX,extentY,cachedAngle=double.NaN,cachedRadius;
    private static readonly IBrush ProgressFill=Brush.Parse("#137E79");
    private static readonly Pen GoldRim=new(Brushes.Gold,5),LockPen=new(Brushes.Gold,3);
    private void LayoutCells()
    {
        double a=angle+(rotating ? turn*Ease(Math.Min(1,Elapsed/320)) : 0);
        double radius=R;
        if(cachedAngle==a && radius==cachedRadius && offsets.Length==Game.Count) return;
        cachedAngle=a;
        cachedRadius=radius;
        if(offsets.Length!=Game.Count)
        {
            offsets=new Vector[Game.Count];
            depth=new double[Game.Count];
            ids=new int[Game.Count];
        }
        double cos=Math.Cos(a)*radius,sin=Math.Sin(a)*radius;
        extentX=extentY=0;
        for(int i=0;i<Game.Count;i++)
        {
            var cell=Game.Cells[i];
            double x=cell.Q*1.56-centerX,y=(cell.R+cell.Q*.5)*1.80-centerY;
            var v=new Vector(x*cos-y*sin,x*sin+y*cos);
            offsets[i]=v;
            extentX=Math.Max(extentX,Math.Abs(v.X));
            extentY=Math.Max(extentY,Math.Abs(v.Y));
            ids[i]=i;
            depth[i]=v.Y;
        }
        Array.Sort(depth,ids);
    }
    private Point At(int i)=>i>=Game.Count ? Offer(i-Game.Count) :
        new Point(W/2,(Floor+28)/2+R*.32)+offsets[i]+pan;
    private void ClampPan()
    {
        LayoutCells();
        double dx=Math.Max(0,extentX+R*1.25-W/2);
        double dy=Math.Max(0,extentY+R*2.15-(Floor-28)/2);
        pan=new Vector(Math.Clamp(pan.X,-dx,dx),Math.Clamp(pan.Y,-dy,dy));
    }
    public HoneyBoard()
    {
        ClipToBounds=true;
        Focusable=true;
        timer.Tick+=(_,_)=>{
            if(Elapsed>=Duration)
            {
                dropOrigin=null;
                if(rotating)
                {
                    angle+=turn;
                    rotating=false;
                    ClampPan();
                    timer.Stop();
                }
                else if((step=nextStep)==Game.Steps.Count)
                {
                    timer.Stop();
                    Finished?.Invoke();
                }
                else { started=Environment.TickCount64; Cue(); }
            }
            InvalidateVisual();
        };
        DetachedFromVisualTree+=(_,_)=>{ timer.Stop(); rotating=false; pointer=null; };
        SizeChanged+=(_,_)=>{ if(Game!=null) ClampPan(); };
    }
    public void Reset()
    {
        timer.Stop();
        rotating=false;
        dropOrigin=null;
        angle=0;
        pan=default;
        centerX=Game.Cells.Max(c=>c.Q)*.78;
        centerY=Game.Cells.Max(c=>c.R+c.Q*.5)*.90;
        cachedAngle=double.NaN;
        LayoutCells();
        Select(HoneyTool.None);
    }
    public void Select(HoneyTool tool,int index=-1)
    {
        Tool=tool; Selection=index;
        over=-1;
        InvalidateVisual();
    }
    public void Rotate(int dir)
    {
        if(Busy || pointer!=null) return;
        turn=dir*Math.PI/3;
        rotating=true;
        started=Environment.TickCount64;
        timer.Start();
    }
    private const double UnlockDuration=430;
    private readonly Dictionary<int,double> openings=new();
    private static readonly Geometry Shackle=Geometry.Parse("M-7 0 V-6 A7 7 0 0 1 7 -6 V0");
    private static void DrawOpening(DrawingContext c,double u)
    {
        using var fade=c.PushOpacity(1-u*u);
        double rise=Ease(u);
        using(c.PushTransform(Matrix.CreateScale(.96-.14*rise,.96-.14*rise)))
            c.DrawGeometry(null,GoldRim,Hex);
        using(c.PushTransform(Matrix.CreateTranslation(0,-6-15*rise)))
        {
            c.DrawRectangle(Brushes.Gold,null,new Rect(-11,0,22,15),3,3);
            using(c.PushTransform(Matrix.CreateTranslation(-10*rise,-13*rise))) c.DrawGeometry(null,LockPen,Shackle);
        }
        for(int j=0;j<6;j++)
        {
            double a=j*Math.PI/3;
            double radius=15+30*rise;
            c.DrawEllipse(Brushes.Wheat,null,new Point(radius*Math.Cos(a),radius*Math.Sin(a)),3,3);
        }
    }
    private void Cue()
    {
        var s=Game.Steps[step];
        nextStep=step+1;
        if(s.To==-2)
        {
            // Independent completed piles share a clock. A pour starts a new wave.
            int longest=s.Count;
            while(nextStep<Game.Steps.Count && Game.Steps[nextStep].To==-2)
                longest=Math.Max(longest,Game.Steps[nextStep++].Count);
            clearTime=(longest-1)*ChipDelay+PopTime+90;
            openings.Clear();
            int points=s.Points;
            for(int k=0;k<longest;k++)
            {
                int before=points;
                for(int j=step;j<nextStep;j++)
                    if(k<Game.Steps[j].Count) points+=Game.Steps[j].Multiplier;
                for(int i=0;i<Game.Count;i++)
                {
                    int need=Game.Cells[i].Unlock;
                    if(need<=before || need>points) continue;
                    double at=k*ChipDelay+PopTime;
                    openings[i]=at;
                    clearTime=Math.Max(clearTime,at+UnlockDuration);
                }
            }
        }
        if(Game.Sound) GameAudio.Play?.Invoke(s.From<0 ? "shuffle" : s.To==-2 ? "triple" : s.To<0 ? "crystalMatch" : s.From>=Game.Count ? "tile" : "merge");
    }
    public void Animate()
    {
        result=Game.Steps[^1].From<0 ? Game.Snapshot() : [];
        Select(HoneyTool.None);
        step=0;
        started=Environment.TickCount64;
        timer.Start();
        Cue();
    }

    private int Hit(Point p)
    {
        if(p.Y<25 || p.Y>=Floor) return -1;
        int best=-1;
        double d=R*R*.98*.98;
        for(int i=0;i<Game.Count;i++)
        {
            var delta=p-At(i);
            double dist=delta.X*delta.X+delta.Y*delta.Y;
            if(dist<d) { d=dist; best=i; }
        }
        if(best<0)
            for(int i=0;i<Game.Count;i++)
                if(Game.Occupied(i) && ((Vector)(p-(At(i)-new Vector(0,Gap*(Game[i].Count-1))))).Length<R*.85) return i;
        return best;
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(Busy || pointer!=null || Game.Won || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        mouse=start=e.GetPosition(this);
        pointer=e.Pointer;
        pointer.Capture(this);
        panStart=pan;
        dragged=false;
        source=-1;
        int id=Hit(start);
        if(Tool==HoneyTool.Move && Game.Occupied(id)) source=id;
        else if(Tool==HoneyTool.None && start.Y>=Floor)
            for(int k=0;k<3;k++)
                if(Math.Abs(start.X-Offer(k).X)<OfferR*1.3 && Game[Game.Count+k].Count>0) source=Game.Count+k;
        e.Handled=true;
        InvalidateVisual();
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if(e.Pointer!=pointer) return;
        mouse=e.GetPosition(this);
        if(((Vector)(mouse-start)).Length<6 && !dragged) return;
        dragged=true;
        if(source<0 && start.Y<Floor)
        {
            pan=panStart+(mouse-start);
            ClampPan();
        }
        else over=Hit(mouse);
        InvalidateVisual();
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if(pointer==e.Pointer) { pointer=null; source=over=-1; InvalidateVisual(); }
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if(pointer!=e.Pointer) return;
        mouse=e.GetPosition(this);
        int from=source, to=Hit(mouse);
        pointer=null;
        source=over=-1;
        e.Pointer.Capture(null);
        e.Handled=true;
        if(dragged && from>=0)
        {
            dropOrigin=mouse;
            Drop?.Invoke(from,to);
            if(!Busy) dropOrigin=null;
        }
        else if(!dragged)
        {
            if(from>=Game.Count) Select(HoneyTool.None,Selection==from ? -1 : from);
            else if(Selection>=0 && Tool!=HoneyTool.Break && !Game.Occupied(to)) Drop?.Invoke(Selection,to);
            else Pick?.Invoke(to);
        }
        InvalidateVisual();
    }

    private void ClearPile(DrawingContext c,Point origin,Honeycomb.Step group,double ms)
    {
        var stack=group.Before[group.From];
        int startedCount=Math.Min(group.Count,1+(int)(ms/ChipDelay));
        Pile(c,origin,stack,stack.Length-startedCount,R*.96);
        for(int k=startedCount-1;k>=0;k--)
        {
            double u=(ms-k*ChipDelay)/PopTime;
            if(u>=1) break;
            int index=stack.Length-1-k;
            byte color=stack[index];
            var center=origin-new Vector(0,index*Gap+R*1.14*u);
            double radius=R*.96*(1-u*u)*(1+.11*Math.Sin(Math.PI*u));
            using var fade=c.PushOpacity(1-u*u);
            Chip(c,center,color,radius);
            for(int j=0;j<6;j++)
            {
                double angle=j*Math.PI/3;
                var mote=center+new Vector(Math.Cos(angle),Math.Sin(angle))*R*(.75+.54*u);
                c.DrawEllipse(Finishes[color].Light,null,mote,R*.068,R*.068);
            }
        }
        double end=(group.Count-1)*ChipDelay+PopTime;
        double alpha=Math.Clamp((ms-end+180)/150,0,1)*Math.Clamp((clearTime-ms)/90,0,1);
        if(alpha<=0) return;
        using var opacity=c.PushOpacity(alpha);
        string points=group.Multiplier>1 ? $"+{group.Count*group.Multiplier} (×{group.Multiplier})" : "+"+group.Count;
        Label(c,points,origin-new Vector(0,R*.45*alpha),Math.Min(20,R*.5),Brushes.Gold);
    }

    private void Pile(DrawingContext c,Point p,IReadOnlyList<byte> pile,int count,double r)
    {
        if(r<=0) return;
        for(int k=0;k<count;k++) Chip(c,p-new Vector(0,k*r*.109),pile[k],r,1,k==count-1);
    }
    public override void Render(DrawingContext c)
    {
        if(Game==null || W<1 || H<1) return;
        c.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,W,H));
        var action=Busy && !rotating ? Game.Steps[step] : null;
        double t=Busy ? Math.Min(1,Elapsed/Duration) : 1;
        double score=action?.Points??Game.Score;
        double ms=t*clearTime;
        if(action?.To==-2)
            for(int j=step;j<nextStep;j++)
            {
                var group=Game.Steps[j];
                int gone=Math.Clamp((int)Math.Floor((ms-PopTime)/ChipDelay)+1,0,group.Count);
                score+=gone*group.Multiplier;
            }
        IReadOnlyList<byte> P(int i)=>action==null ? Game[i] : action.Before[i];
        var after=action!=null && step+1<Game.Steps.Count ? Game.Steps[step+1].Before : result;
        LayoutCells();
        using(c.PushClip(new Rect(0,26,W,Math.Max(0,Floor-26))))
        {
            foreach(int i in ids)
            {
                var p=At(i);
                if(p.X<-R || p.X>W+R || p.Y<26-R || p.Y>Floor+R) continue;
                bool locked=Game.Cells[i].Unlock>score, target=over==i && Game.Free(i);
                using var pos=c.PushTransform(Matrix.CreateScale(R/50,R/50)*Matrix.CreateTranslation(p.X,p.Y));
                using(c.PushTransform(Matrix.CreateTranslation(0,6))) c.DrawGeometry(Recess,null,Hex);
                c.DrawGeometry(locked ? Ink : target ? Brushes.Teal : Tops[0],target || Selection==i ? GoldRim : Rim,Hex);
                if(locked)
                {
                    using(c.PushTransform(Matrix.CreateTranslation(0,-14))) c.DrawGeometry(null,LockPen,Lock);
                    Label(c,Game.Cells[i].Unlock.ToString(),new(0,18),22,Brushes.Wheat);
                }
                else if(action?.To==-2 && openings.TryGetValue(i,out double at) && ms>=at && ms<at+UnlockDuration)
                    DrawOpening(c,(ms-at)/UnlockDuration);
            }
            foreach(int i in ids)
            {
                if(source==i && dragged || P(i).Count==0) continue;
                var point=At(i);
                if(point.X<-R || point.X>W+R || point.Y<26-R || point.Y>Floor+R*2+Gap*P(i).Count) continue;
                if(action?.To==-2)
                {
                    bool clearing=false;
                    for(int j=step;j<nextStep;j++)
                    {
                        var group=Game.Steps[j];
                        if(group.From!=i) continue;
                        ClearPile(c,At(i),group,ms);
                        clearing=true;
                        break;
                    }
                    if(clearing) continue;
                }
                int n=P(i).Count-(action?.From==i ? action.Count : 0);
                if(n<=0) continue;
                Pile(c,point,P(i),n,R*.96);
                if(Selection==i)
                {
                    using var m=c.PushTransform(Matrix.CreateScale(R/48,R/48)*Matrix.CreateTranslation(point.X,point.Y-(n-1)*Gap));
                    c.DrawGeometry(null,new Pen(Brushes.Gold,6),Hex);
                }
            }
        }
        c.DrawRectangle(Recess,null,new Rect(0,Floor,W,Tray),16,16);
        for(int j=0;j<3;j++)
        {
            int i=Game.Count+j;
            var p=Offer(j);
            c.DrawEllipse(Ink,Selection==i ? new Pen(Brushes.Gold,3) : null,p,OfferR*1.16,OfferR*.88);
            if(action?.From<0)
            {
                double a=Ease(t);
                var deck=t<.5 ? P(i) : after[i];
                Pile(c,p+new Vector((t<.5 ? -a : 1-a)*W,0),deck,deck.Count,OfferR);
            }
            else if(action?.From!=i && !(source==i && dragged)) Pile(c,p,P(i),P(i).Count,OfferR);
        }
        c.DrawRectangle(Ink,null,new Rect(0,1,W,22),11,11);
        c.DrawRectangle(ProgressFill,null,new Rect(0,1,W*Math.Min(1,score/Game.Target),22),11,11);
        Label(c,$"{(int)score} / {Game.Target}",Meter,14,Brushes.White);
        if(action!=null && action.From>=0 && action.To!=-2)
        {
            var s=action;
            var src=step==0 && dropOrigin is Point origin ? origin : At(s.From);
            int n=P(s.From).Count;
            if(s.To>=0 && s.From<Game.Count && n>s.Count-1 && P(s.To).Count>0)
            {
                for(int k=0;k<s.Count;k++)
                {
                    double u=Math.Clamp(t*1.9-.9*k/Math.Max(1,s.Count-1),0,1);
                    var a=src-new Vector(0,(n-1-k)*Gap);
                    var b=At(s.To)-new Vector(0,(P(s.To).Count+k)*Gap);
                    var p=a+(b-a)*Ease(u)-new Vector(0,R*1.65*Math.Sin(Math.PI*u));
                    Chip(c,p,P(s.From)[n-1],R*.96,Math.Cos(Math.PI*u));
                }
            }
            else if(s.To>=0)
            {
                var p=src+(At(s.To)-src)*Ease(t)-new Vector(0,R*Math.Sin(t*Math.PI));
                Pile(c,p,P(s.From),n,R*(1+.10*Math.Sin(t*Math.PI*2)));
            }
            else
            {
                var p=src-new Vector(0,(n-1)*Gap);
                Pile(c,src,P(s.From).Skip(n-s.Count).ToArray(),s.Count,R*(1-Ease(t)));
                using var fade=c.PushOpacity(Math.Min(1,3*(1-t)));
                for(int j=0;j<16;j++)
                {
                    double a=j*Math.PI/8;
                    var dest=p;
                    var spark=dest+new Vector(Math.Cos(a),Math.Sin(a))*R*1.6*Math.Sin(t*Math.PI);
                    c.DrawEllipse(j%2==0 ? Brushes.Gold : Brushes.White,null,spark,3,3);
                }

            }
        }
        if(pointer!=null && source>=0 && dragged) Pile(c,mouse,P(source),P(source).Count,R);
    }
}
