using System;
using AlisGames.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using static AlisGames.Core.Crystals;

namespace AlisGames;

public sealed class CrystalCover : Control
{
    private static readonly Lazy<Bitmap> Atlas=new(() =>
    {
        using var stream=AssetLoader.Open(new Uri("avares://AlisGames/Assets/crystals.png"));
        return Bitmap.DecodeToWidth(stream,768,BitmapInterpolationMode.HighQuality);
    });

    internal static void Gem(DrawingContext c,int index,double x,double y,double size)
    {
        var atlas=Atlas.Value;
        double w=atlas.Size.Width/3,h=atlas.Size.Height/3;
        c.DrawImage(atlas,new Rect(index%3*w+2,index/3*h+2,w-4,h-4),new Rect(x-size/2,y-size/2,size,size));
    }
    public override void Render(DrawingContext c)
    {
        Gem(c,4,62,104,116);
        Gem(c,2,279,102,116);
        Gem(c,8,170,85,169);
        Gem(c,7,72,33,45);
        Gem(c,7,270,24,30);
    }
}

public sealed class CrystalBoard : Control
{
    public Crystals Game { get; set; }=null!;
    public int Selected { get; private set; }=-1;
    public CrystalPower Tool { get; set; }
    public event Action<int,int,CrystalPower>? Move;
    public event Action? Finished;
    public event Action<int>? ProgressChanged;
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer ambient=new() { Interval=TimeSpan.FromMilliseconds(40) };
    private long idleStart;
    public (int A,int B)? HintPair { get; private set; }
    private static readonly Pen HintPen=new(Brushes.Aquamarine,6);
    private static readonly Geometry Spark=Geometry.Parse("M0 -19 Q2 -2 16 0 Q2 2 0 19 Q-2 2 -16 0 Q-2 -2 0 -19Z");
    private int pressed=-1,wave,from,to;
    private Point start;
    private IPointer? pointer;
    private long began;
    private bool progressSent;
    public bool Busy => timer.IsEnabled;
    private static readonly IBrush[] Tiles=[Brush.Parse("#302953"),Brush.Parse("#3B3366")];
    private static readonly Pen SelectionPen=new(Brushes.Gold,5);
    private static readonly Pen Ring=new(Brushes.White,3);
    public CrystalBoard()
    {
        AttachedToVisualTree+=(_,_)=>{ ResetHint(); ambient.Start(); };
        DetachedFromVisualTree+=(_,_)=>{ timer.Stop(); ambient.Stop(); };
        ambient.Tick+=(_,_)=>{
            if(Busy || !IsEffectivelyEnabled || Game==null || Game.Won) return;
            if(pointer==null && Tool==0 && Environment.TickCount64-idleStart>=10000)
                HintPair??=Game.FindMove();
            InvalidateVisual();
        };
        timer.Tick+=(_,_)=>{
            if(!progressSent && Elapsed>=Slide+Burst-100)
            {
                progressSent=true;
                ProgressChanged?.Invoke(Game.Waves[wave].Progress);
            }
            if (Elapsed>=Duration)
            {
                progressSent=false;
                wave++;
                began=Environment.TickCount64;
                if(wave==Game.Waves.Count)
                {
                    timer.Stop();
                    ResetHint();
                    Finished?.Invoke();
                }
                else SoundWave();
            }
            InvalidateVisual();
        };
    }
    private long Elapsed=>Environment.TickCount64-began;
    private int Slide=>wave==0 && from!=to ? 145 : 0;
    private int Burst=>Game.Waves[wave].Effects.Count>0 ? 460 : 180;
    private int Duration=>Slide+Burst+260;

    public void ResetHint()
    {
        idleStart=Environment.TickCount64;
        HintPair=null;
    }

    private void SoundWave()
    {
        if(!Game.Sound) return;
        var fx=Game.Waves[wave].Effects;
        string key=fx.Count==0 ? (wave==0 ? "crystalMatch" : "crystalCascade") :
            fx[0].Kind switch { CrystalPower.Flower=>"crystalFlower",CrystalPower.Star=>"crystalStar",_=>"crystalPrism" };
        GameAudio.Play?.Invoke(key);
    }

    public void Animate(int a,int b)
    {
        from=a; to=b; wave=0; progressSent=false;
        began=Environment.TickCount64;
        SoundWave();
        timer.Start();
        InvalidateVisual();
    }

    public void Clear()
    {
        ResetHint();
        Tool=0;
        Selected=-1;
        InvalidateVisual();
    }

    private static int Cell(Point p) => p.X<0 || p.Y<0 || p.X>=800 || p.Y>=1000 ? -1 :
        (int)(p.X/100)+8*(int)(p.Y/100);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(Busy || pointer!=null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        ResetHint();
        start=e.GetPosition(this);
        pressed=Cell(start);
        if(pressed<0) return;
        pointer=e.Pointer;
        pointer.Capture(this);
        e.Handled=true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) => pointer=null;

    // Commit once the swipe direction is clear, even if the finger then leaves the board.
    private bool Swipe(PointerEventArgs e)
    {
        if(Tool!=0) return false;
        var p=e.GetPosition(this);
        double dx=p.X-start.X,dy=p.Y-start.Y;
        if(Math.Max(Math.Abs(dx),Math.Abs(dy))<26) return false;
        int step=Math.Abs(dx)>Math.Abs(dy) ? Math.Sign(dx) : 8*Math.Sign(dy);
        int origin=pressed;
        pointer=null;
        e.Pointer.Capture(null);
        Selected=-1;
        Move?.Invoke(origin,origin+step,0);
        e.Handled=true;
        return true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if(e.Pointer==pointer && !Busy) Swipe(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if(e.Pointer!=pointer || Swipe(e)) return;
        int i=Cell(e.GetPosition(this));
        pointer=null;
        e.Pointer.Capture(null);
        if(i<0 || Busy) return;
        if(Tool!=0) { Move?.Invoke(i,i,Tool); return; }
        if(Power(Game[i])!=0) Move?.Invoke(i,i,0);
        else if(Selected>=0 && Math.Abs(i%8-Selected%8)+Math.Abs(i/8-Selected/8)==1)
            Move?.Invoke(Selected,i,0);
        else Selected=Selected==i ? -1 : i;
        InvalidateVisual();
    }

    private static void Piece(DrawingContext c,byte value,double x,double y,double scale)
    {
        if(value==0 || scale<=0) return;
        CrystalCover.Gem(c,Color(value)-1,x,y,93*scale);
        if(Power(value)==0) return;
        double r=27*scale;
        c.DrawEllipse(Brushes.MidnightBlue,Ring,new Point(x+r*.65,y+r*.65),r,r);
        CrystalCover.Gem(c,5+(int)Power(value),x+r*.65,y+r*.65,2*r);
    }

    public override void Render(DrawingContext c)
    {
        if(Game==null) return;
        using var clip=c.PushClip(new Rect(Bounds.Size));
        for(int i=0;i<Count;i++)
        {
            int x=i%8,y=i/8;
            c.DrawRectangle(Tiles[(x+y)%2],i==Selected ? SelectionPen : null,new Rect(x*100+3,y*100+3,94,94),18,18);
        }
        var frame=Busy ? Game.Waves[wave] : null;
        double time=Elapsed-Slide;
        long now=Environment.TickCount64;
        int burst=frame==null ? 0 : Burst;
        for(int i=0;i<Count;i++)
        {
            double x=i%8*100+50,y=i/8*100+50;
            if(frame==null)
            {
                bool suggest=HintPair is { } pair && (i==pair.A || i==pair.B);
                double pulse=.5+.5*Math.Sin((now-idleStart)*.007);
                if(suggest)
                {
                    using var opacity=c.PushOpacity(.48+.52*pulse);
                    c.DrawRectangle(Brush.Parse("#4030FFE0"),HintPen,new Rect(x-46,y-46,92,92),18,18);
                }
                Piece(c,Game[i],x,y,suggest ? .88+.12*pulse : 1);
                double phase=(now+i*1763L)%(6500+i*137)/650d;
                if(phase<1)
                {
                    double s=Math.Sin(Math.PI*phase);
                    using var twist=c.PushTransform(Matrix.CreateScale(s,s)*Matrix.CreateRotation(phase*1.25)*
                        Matrix.CreateTranslation(x-19+phase*15,y-16));
                    c.DrawGeometry(Brushes.White,null,Spark);
                }
                continue;
            }
            if(time<0)
            {
                int other=i==from ? to : i==to ? from : i;
                double t=-time/Slide;
                Piece(c,frame.Before[i],x+(other%8-i%8)*100*t,y+(other/8-i/8)*100*t,1);
            }
            else if(time<burst)
            {
                bool gone=frame.Cleared[i]==0;
                double t=Math.Clamp((time-(burst-180))/180,0,1);
                Piece(c,gone ? frame.Before[i] : frame.Cleared[i],x,y,gone ? 1-t*t : 1);
                if(!gone || t<=0) continue;
                using var fade=c.PushOpacity(1-t);
                for(int k=0;k<6;k++)
                {
                    double a=k*Math.Tau/6+t;
                    c.DrawEllipse(k%2==0 ? Brushes.Gold : Brushes.White,null,
                        new Point(x+Math.Cos(a)*55*t,y+Math.Sin(a)*55*t),6,6);
                }
            }
            else
            {
                int src=Count-8+i%8;
                for(int row=9;row>=i/8;row--)
                {
                    while(src>=0 && frame.Cleared[src]==0) src-=8;
                    if(row>i/8) src-=8;
                }
                double fall=Math.Min(1,(time-burst)/260);
                Piece(c,frame.After[i],x,y-(i-src)/8*100*(1-fall*fall),1);
            }
        }
        if(frame!=null && time>=0 && time<burst && frame.Effects.Count>0)
            DrawEffects(c,frame,time/burst);
    }

    private static readonly IBrush[] Rainbow=[Brushes.HotPink,Brushes.Aqua,Brushes.Gold,Brushes.Orchid,Brushes.Aquamarine];
    private static readonly Pen BoltCore=new(Brushes.White,4, lineCap:PenLineCap.Round,lineJoin:PenLineJoin.Round);

    private static void Lightning(DrawingContext c,Point origin,Point target,IBrush color,double t,int seed)
    {
        Vector direction=target-origin;
        double distance=direction.Length;
        if(distance<1) return;
        var side=new Vector(-direction.Y,direction.X)/distance;
        double reach=1-Math.Pow(1-Math.Min(1,t*1.8),3);
        var tip=origin+direction*reach;
        int steps=Math.Max(3,(int)(distance/32));
        var bolt=new StreamGeometry();
        using(var path=bolt.Open())
        {
            path.BeginFigure(origin,false);
            for(int k=1;k<steps;k++)
            {
                double offset=12*Math.Sin(k*7.83+seed*3.71+t*19)+7*Math.Cos(k*3.2+t*12);
                var point=origin+direction*(reach*k/steps)+side*offset;
                path.LineTo(point);
                if((k+seed)%6==0)
                {
                    double sign=offset>0 ? 1 : -1;
                    var elbow=point+side*(sign*23)+direction*(8/distance);
                    path.LineTo(elbow);
                    path.LineTo(elbow+side*(sign*9)+direction*(20/distance));
                    path.EndFigure(false);
                    path.BeginFigure(point,false);
                }
            }
            path.LineTo(tip);
            path.EndFigure(false);
        }
        using(c.PushOpacity(.26))
            c.DrawGeometry(null,new Pen(color,26,lineCap:PenLineCap.Round,lineJoin:PenLineJoin.Round),bolt);
        c.DrawGeometry(null,new Pen(color,11,lineCap:PenLineCap.Round,lineJoin:PenLineJoin.Round),bolt);
        c.DrawGeometry(null,BoltCore,bolt);
        using var flash=c.PushTransform(Matrix.CreateRotation(t*3)*Matrix.CreateTranslation(tip.X,tip.Y));
        c.DrawGeometry(Brushes.White,null,Spark);
    }

    private static void DrawEffects(DrawingContext c,Wave frame,double t)
    {
        using var fade=c.PushOpacity(Math.Min(1,3*(1-t)));
        foreach(var (cell,kind) in frame.Effects)
        {
            var center=new Point(cell%8*100+50,cell/8*100+50);
            double span=1-Math.Pow(1-t,3);
            if(kind==CrystalPower.Flower)
            {
                using(c.PushOpacity(.28))
                    c.DrawEllipse(Brushes.HotPink,null,center,157*span,157*span);
                c.DrawEllipse(null,new Pen(Brushes.HotPink,11),center,150*span,150*span);
                c.DrawEllipse(null,new Pen(Brushes.Gold,4),center,135*span,135*span);
                for(int k=0;k<12;k++)
                {
                    double angle=k*Math.Tau/12+t*1.4;
                    var p=new Point(center.X+128*span*Math.Cos(angle),center.Y+128*span*Math.Sin(angle));
                    using var petal=c.PushTransform(Matrix.CreateRotation(angle)*Matrix.CreateTranslation(p.X,p.Y));
                    c.DrawEllipse(k%2==0 ? Brushes.DeepPink : Brushes.Orchid,Ring,default,26,12);
                    c.DrawGeometry(Brushes.Gold,null,Spark);
                }
            }
            else if(kind==CrystalPower.Star)
            {
                Lightning(c,center,new Point(0,center.Y),Brushes.Gold,t,1);
                Lightning(c,center,new Point(800,center.Y),Brushes.Gold,t,2);
                Lightning(c,center,new Point(center.X,0),Brushes.Aqua,t,3);
                Lightning(c,center,new Point(center.X,1000),Brushes.Aqua,t,4);
            }
            else
            {
                for(int j=0;j<Count;j++)
                {
                    if(j==cell || Color(frame.Before[cell])!=Color(frame.Before[j])) continue;
                    var target=new Point(j%8*100+50,j/8*100+50);
                    var color=Rainbow[j%Rainbow.Length];
                    Lightning(c,center,target,color,t,j);
                    if(t>.38) c.DrawEllipse(null,new Pen(color,5),target,43*span,43*span);
                }
            }
            CrystalCover.Gem(c,5+(int)kind,center.X,center.Y,90+35*Math.Sin(Math.PI*t));
        }
    }
}
