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
    public event Action<int,int>? Move;
    public event Action? Finished;
    public event Action<int>? ProgressChanged;
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer ambient=new() { Interval=TimeSpan.FromMilliseconds(40) };
    private long idleStart;
    public (int A,int B)? HintPair { get; private set; }
    private static readonly Pen HintPen=new(Brushes.Aquamarine,6);
    private static readonly Geometry Spark=Geometry.Parse("M0 -19 Q2 -2 16 0 Q2 2 0 19 Q-2 2 -16 0 Q-2 -2 0 -19Z");
    internal int[] Arriving=[];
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
            if(pointer==null && Environment.TickCount64-idleStart>=10000)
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

    private (int A,int B,long Start)? returning;
    public (int A,int B)? ReturningPair => returning is { } pair ? (pair.A,pair.B) : null;
    public void AnimateReturn(int a,int b)
    {
        if((uint)a>=Count || (uint)b>=Count || Math.Abs(a%Crystals.Width-b%Crystals.Width)+Math.Abs(a/Crystals.Width-b/Crystals.Width)!=1) return;
        returning=(a,b,Environment.TickCount64);
        if(Game.Sound) GameAudio.Play?.Invoke("retry");
    }

    public void ResetHint()
    {
        returning=null;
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
        purchase=-1;
        Selected=-1;
        InvalidateVisual();
    }

    private static int Cell(Point p) => p.X<0 || p.Y<0 || p.X>=800 || p.Y>=1000 ? -1 :
        (int)(p.X/100)+8*(int)(p.Y/100);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(Busy || pointer!=null && pointer!=e.Pointer && pointer.Captured==this || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        ResetHint();
        start=e.GetPosition(this);
        pressed=Cell(start);
        if(pressed<0 || Shielded(Game[pressed])) { Selected=-1; InvalidateVisual(); return; }
        pointer=e.Pointer;
        pointer.Capture(this);
        e.Handled=true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if(pointer==e.Pointer) pointer=null;
    }

    // Commit once the swipe direction is clear, even if the finger then leaves the board.
    private bool Swipe(PointerEventArgs e)
    {
        var p=e.GetPosition(this);
        double dx=p.X-start.X,dy=p.Y-start.Y;
        if(Math.Max(Math.Abs(dx),Math.Abs(dy))<26) return false;
        int step=Math.Abs(dx)>Math.Abs(dy) ? Math.Sign(dx) : 8*Math.Sign(dy);
        int origin=pressed;
        pointer=null;
        e.Pointer.Capture(null);
        Selected=-1;
        Move?.Invoke(origin,origin+step);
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
        if(i<0 || Busy || Shielded(Game[i])) return;
        if(Power(Game[i])!=0) Move?.Invoke(i,i);
        else if(Selected>=0 && Math.Abs(i%8-Selected%8)+Math.Abs(i/8-Selected/8)==1)
            Move?.Invoke(Selected,i);
        else Selected=Selected==i ? -1 : i;
        InvalidateVisual();
    }

    private int purchase=-1;
    private long purchasedAt;
    public void RevealPurchase(int i)
    {
        Clear();
        purchase=i;
        purchasedAt=Environment.TickCount64;
    }

    private static readonly Geometry Shield=Geometry.Parse("M0 -44 L41 -29 V-4 Q40 28 0 46 Q-40 28 -41 -4 V-29 Z");
    private static readonly Pen Ice=new(Brush.Parse("#A6F5FF"),6);
    private static readonly IBrush Glass=Brush.Parse("#692D5488");
    internal static void ShieldIcon(DrawingContext c,double x,double y,double scale,int layers=1)
    {
        using var matrix=c.PushTransform(Matrix.CreateScale(scale,scale)*Matrix.CreateTranslation(x,y));
        var metal=layers switch { 6=>Brushes.HotPink,5=>Brushes.OrangeRed,4=>Brushes.Aquamarine,3=>Brushes.Orchid,2=>Brushes.Gold,_=>Brushes.LightCyan };
        c.DrawGeometry(Glass,layers==1 ? Ice : new Pen(metal,6),Shield);
        for(int k=0;k<layers;k++)
            c.DrawEllipse(metal,new Pen(Brushes.MidnightBlue,2),new Point((2*(k%3)-Math.Min(3,layers-3*(k/3))+1)*8,24-15*(k/3)),6,6);
        c.DrawLine(Ring,new Point(-30,-22),new Point(-3,-32));
        c.DrawLine(Ring,new Point(31,-18),new Point(31,2));
    }

    private static void Piece(DrawingContext c,byte value,double x,double y,double scale)
    {
        if(value==0 || scale<=0) return;
        CrystalCover.Gem(c,Color(value)-1,x,y,93*scale);
        if(Shielded(value)) ShieldIcon(c,x,y,scale,Layers(value));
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
                if(returning is { } swap && (i==swap.A || i==swap.B))
                {
                    int other=i==swap.A ? swap.B : swap.A;
                    double t=Math.Clamp((now-swap.Start)/260d,0,1);
                    double offset=50*(1-Math.Cos(2*Math.PI*t));
                    x+=(other%8-i%8)*offset;
                    y+=(other/8-i/8)*offset;
                    if(t>=1) returning=null;
                }
                if(i==purchase && now-purchasedAt<2400)
                {
                    double pulseSize=4+2*Math.Sin((now-purchasedAt)*.012);
                    c.DrawRectangle(null,new Pen(Brushes.Gold,pulseSize),new Rect(x-46,y-46,92,92),18,18);
                }
                bool suggest=HintPair is { } pair && (i==pair.A || i==pair.B);
                double pulse=.5+.5*Math.Sin((now-idleStart)*.007);
                if(suggest)
                {
                    using var opacity=c.PushOpacity(.48+.52*pulse);
                    c.DrawRectangle(Brush.Parse("#4030FFE0"),HintPen,new Rect(x-46,y-46,92,92),18,18);
                }
                Piece(c,Array.IndexOf(Arriving,i)>=0 ? (byte)Color(Game[i]) : Game[i],x,y,suggest ? .88+.12*pulse : 1);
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
                if(Shielded(frame.Cleared[i])) { Piece(c,frame.Cleared[i],x,y,1); continue; }
                int src=Count-8+i%8;
                for(int row=9;row>=i/8;row--)
                {
                    if(Shielded(frame.Cleared[row*8+i%8])) continue;
                    while(src>=0 && (frame.Cleared[src]==0 || Shielded(frame.Cleared[src]))) src-=8;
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

    internal static void Lightning(DrawingContext c,Point origin,Point target,IBrush color,double t,int seed)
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
                for(int j=0;j<Count;j++)
                    if(j!=cell && Math.Abs(j%8-cell%8)<=1 && Math.Abs(j/8-cell/8)<=1)
                        Lightning(c,center,new Point(j%8*100+50,j/8*100+50),Brushes.HotPink,t,j);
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
