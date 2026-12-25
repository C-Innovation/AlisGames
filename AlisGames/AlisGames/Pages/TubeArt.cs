using System;
using System.Globalization;
using System.Linq;
using AlisGames.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace AlisGames;

// The same glass and liquid drawing is used for the menu illustration and board.
public sealed class TubeArt : Control
{
    private static readonly IBrush[] Paints = new[]{"#FF84CF","#EF394D","#45CAF9","#FFB631","#56D66E",
        "#9F64FF","#056A56","#4B61ED","#AA542D","#D0EA3C","#F4E5C3","#FD7127","#6B244C","#299A9D","#858C9F"}.Select(x=>Brush.Parse(x)).ToArray();
    private static readonly IBrush Glass=Brush.Parse("#403D609D"), Shadow=Brush.Parse("#50110C32"),
        Reflection=Brush.Parse("#55FFFFFF"), Ice=Brush.Parse("#BDE7FF"), Gold=Brush.Parse("#FFD26B"),
        Mask=Brush.Parse("#43507C"), Green=Brush.Parse("#63FFCE");
    private static readonly Geometry Body=Geometry.Parse("M-26 0 H26 V144 A26 26 0 0 1 -26 144 Z");
    private static readonly Geometry Mini=Geometry.Parse("M-26 0 H26 V24 A26 26 0 0 1 -26 24 Z");
    private static readonly Geometry Check=Geometry.Parse("M-11 0 L-3 8 12 -9");
    private static readonly FormattedText Question=new("?",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
        new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),26,Brushes.White);
    private static readonly FormattedText[] Numbers=Enumerable.Range(1,15).Select(i=>new FormattedText(
        i.ToString(),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
        new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),20,Brushes.White)).ToArray();
    public Flasks? Game { get; set; }
    public bool Labels { get; set; }
    public int Selected { get; set; }=-1;
    public event Action<int>? Pick;
    public event Action? PourCompleted;
    public event Action<int>? FlowStarted;
    public event Action? GlassFilled;
    private const double Travel=360, Fall=105, Return=330, SparkTime=710;
    private sealed class Motion(int source,int target,int color,int amount,bool complete)
    {
        public readonly int From=source, To=target, Color=color, Amount=amount;
        public readonly long Start=Environment.TickCount64;
        public readonly double FlowTime=310+amount*115;
        public readonly bool Complete=complete;
        public double Landing => Travel+FlowTime+Fall;
        public double Received(long now) => Smooth((now-Start-Travel-Fall)/FlowTime);
        public bool Sounded, Celebrated;
    }
    private readonly System.Collections.Generic.List<Motion> motions=[];
    public bool IsPouring => motions.Count!=0;
    public bool IsBusy(int i) => motions.Any(m=>m.From==i || m.To==i);
    private int pressed=-1;
    private readonly DispatcherTimer timer=new(){ Interval=TimeSpan.FromMilliseconds(16) };

    public TubeArt()
    {
        timer.Tick+=(_,_)=>{
            long now=Environment.TickCount64;
            for(int i=motions.Count-1;i>=0;i--)
            {
                var m=motions[i];
                long elapsed=now-m.Start;
                if(!m.Sounded && elapsed>=Travel)
                {
                    m.Sounded=true;
                    if(elapsed<Travel+m.FlowTime) FlowStarted?.Invoke(m.Amount);
                }
                if(m.Complete && !m.Celebrated && elapsed>=m.Landing)
                {
                    m.Celebrated=true;
                    GlassFilled?.Invoke();
                }
                if(elapsed>=m.Landing+(m.Complete?SparkTime:Return)) motions.RemoveAt(i);
            }
            if(!IsPouring)
            {
                timer.Stop();
                PourCompleted?.Invoke();
            }
            InvalidateVisual();
        };
        DetachedFromVisualTree+=(_,_)=>Clear();
    }
    public void Animate(int source,int target,int id,int units)
    {
        motions.Add(new Motion(source,target,id,units,Game!.Finished(target)));
        timer.Start();
        InvalidateVisual();
    }
    public void Clear()
    {
        timer.Stop();
        motions.Clear();
        Selected=pressed=-1;
        InvalidateVisual();
    }

    private (int Cols,double Scale) Layout()
    {
        int count=Game!.Count;
        int columns=1;
        double best=0;
        for(int c=1;c<=count;c++)
        {
            int rows=(count+c-1)/c;
            double scale=Math.Min(Bounds.Width/(c*85),Bounds.Height/(rows*226+114));
            if(scale>best) {best=scale; columns=c;}
        }
        return (columns,Math.Min(1.65,best));
    }
    private Point Center(int index,int cols,double scale)
    {
        int row=index/cols, count=Game!.Count;
        int n=Math.Min(cols,count-row*cols);
        return new Point(Bounds.Width/2+((index%cols)-(n-1)/2d)*85*scale,
            Bounds.Height/2+57*scale+(row-((count-1)/cols)/2d)*226*scale);
    }
    private int Hit(Point p)
    {
        if(Game==null) return -1;
        var (cols,s)=Layout();
        for(int i=0;i<Game.Count;i++)
        {
            var pos=Center(i,cols,s);
            if(Math.Abs(p.X-pos.X)<42*s && Math.Abs(p.Y-pos.Y)<111*s) return IsBusy(i)?-1:i;
        }
        return -1;
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) pressed=Hit(e.GetPosition(this));
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if(pressed>=0 && pressed==Hit(e.GetPosition(this))) Pick?.Invoke(pressed);
        pressed=-1;
    }

    public override void Render(DrawingContext c)
    {
        if(Game==null)
        {
            int[][] sample=[[1,0,5,2],[5,2,4,0],[2,4,3,1]];
            for(int i=0;i<3;i++)
            {
                using var pos=c.PushTransform(Matrix.CreateTranslation(170+(i-1)*81,i==1?13:28));
                using var angle=c.PushTransform(Matrix.CreateRotation((i-1)*.17));
                using var size=c.PushTransform(Matrix.CreateScale(.8,.8));
                DrawGlass(c,i,4,false,false,sample[i],0);
            }
            return;
        }
        c.DrawRectangle(Brushes.Transparent,null,new Rect(Bounds.Size));
        var (cols,s)=Layout();
        if(s<=0) return;
        long now=Environment.TickCount64;
        for(int i=0;i<Game.Count;i++)
        {
            if (motions.Any(m=>m.From==i && now-m.Start<m.Landing+Return)) continue;
            var incoming=motions.Find(m=>m.To==i);
            double received=incoming?.Received(now)??1;
            var center=Center(i,cols,s);
            bool small=Game.Capacity(i)==1;
            double top=center.Y+s*((small?34:-86)-(Selected==i?15:0));
            using var pos=c.PushTransform(Matrix.CreateTranslation(center.X,top));
            using var scale=c.PushTransform(Matrix.CreateScale(s,s));
            DrawGlass(c,i,Game.Height(i),Selected==i,Game.Finished(i) && received>=1,null,
                -(incoming?.Amount??0)*(1-received));
        }
        foreach(var m in motions)
            if(now-m.Start<m.Landing+Return) DrawPour(c,m,now-m.Start,m.Received(now),cols,s);
        foreach(var m in motions)
        {
            double t=(now-m.Start-m.Landing)/SparkTime;
            if(!m.Complete || t<0 || t>=1) continue;
            var center=Center(m.To,cols,s);
            using var pos=c.PushTransform(Matrix.CreateTranslation(center.X,center.Y));
            using var scale=c.PushTransform(Matrix.CreateScale(s,s));
            Celebrate(c,t);
        }
    }

    private static readonly Geometry Star=Geometry.Parse("M0 -10 L2 -2 8 0 2 2 0 10 -2 2 -8 0 -2 -2 Z");
    private static void Celebrate(DrawingContext c,double t)
    {
        double spread=1-(1-t)*(1-t);
        using var fade=c.PushOpacity(1-t*t);
        using(var glow=c.PushOpacity(.42*(1-t)))
            c.DrawRectangle(Green,new Pen(Brushes.White,3),new Rect(-31-8*t,-90-10*t,62+16*t,180+20*t),30,30);
        for(int k=0;k<14;k++)
        {
            double a=k*Math.PI/7;
            double radius=(k%3==0?1.15:1)*spread;
            double size=(.55+.55*Math.Sin(t*Math.PI))*(k%2==0?1:.65);
            using var transform=c.PushTransform(Matrix.CreateScale(size,size)*Matrix.CreateRotation(t*2+k)*
                Matrix.CreateTranslation((22+24*radius)*Math.Cos(a),(49+55*radius)*Math.Sin(a)-20*t));
            c.DrawGeometry(k%2==0?Gold:Brushes.White,null,Star);
        }
    }

    private static double Smooth(double t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    // Work in tube-local units, using the lower edge of the mouth as the pivot.
    private void DrawPour(DrawingContext c,Motion motion,double time,double received,int cols,double s)
    {
        var game=Game!;
        int from=motion.From,to=motion.To,color=motion.Color,amount=motion.Amount;
        double flowTime=motion.FlowTime;
        var a=Center(from,cols,s);
        var b=Center(to,cols,s);
        bool small=game.Capacity(from)==1;
        double sourceY=a.Y+(small?34:-86)*s;
        double targetY=b.Y+(game.Capacity(to)==1?34:-86)*s;
        int sign=b.X>=Bounds.Width/2 ? 1 : -1;
        double space=sign>0 ? b.X : Bounds.Width-b.X;
        double reach=small?83:184;
        double movingScale=Math.Min(s,(space-5)/reach);
        double end=Travel+flowTime;
        double returned=Smooth((time-end-Fall)/Return);
        double travel=Smooth((time-70)/(Travel-70))*(1-returned);
        double lift=Smooth(time/100)*(1-Smooth((time-end-Fall-Return+90)/90));
        double drained=Smooth((time-Travel)/flowTime);
        double extra=amount*(1-drained);
        double fill=game.Height(from)+extra;
        double angle=sign*SpillAngle(fill,small)*Smooth((time-140)/(Travel-140))*
                     (1-Smooth((time-end-Fall)/(Return*.76)));
        double zoom=s+(movingScale-s)*travel;
        double lipY=targetY-65*s;
        double pourX=b.X-sign*26*Math.Cos(angle)*zoom;
        double pourY=lipY-26*Math.Abs(Math.Sin(angle))*zoom;
        double x=a.X+(pourX-a.X)*travel;
        double y=sourceY+(pourY-sourceY)*travel-(1-travel)*s*(15*(1-returned)+48*lift);

        if(time>Travel && time<end+Fall)
        {
            double front=Math.Clamp((time-Travel)/Fall,0,1);
            double tail=Math.Clamp((time-end)/Fall,0,1);
            double surface=targetY+s*((game.Capacity(to)==1?50:170)-40*(game.Height(to)-amount*(1-received)));
            double startY=lipY+(surface-lipY)*tail*tail;
            double stopY=lipY+(surface-lipY)*front*front;
            double width=8*s;
            c.DrawRectangle(Paints[color],null,new Rect(b.X-width/2,startY,width,stopY-startY+2*s),width/2,width/2);
            c.DrawLine(new Pen(Reflection,2*s),new Point(b.X-2*s,startY),new Point(b.X-2*s,stopY));
            c.DrawEllipse(Paints[color],null,new Point(b.X,stopY),4*s,5*s);
            if(front==1)
            {
                c.DrawEllipse(Paints[color],null,new Point(b.X,surface),13*s,3*s);
                for(int k=0;k<4;k++)
                {
                    double u=((time-Travel+k*43)%180)/180;
                    c.DrawEllipse(Paints[color],null,new Point(b.X+(k%2==0?1:-1)*(4+12*u)*s,
                        surface-13*s*Math.Sin(Math.PI*u)),2*s,2*s);
                }
            }
        }

        using var origin=c.PushTransform(Matrix.CreateTranslation(x,y));
        using var scale=c.PushTransform(Matrix.CreateScale(zoom,zoom));
        using var tilt=c.PushTransform(Matrix.CreateRotation(angle));
        DrawGlass(c,from,game.Height(from),false,false,null,extra,angle,color);
    }

    // Integrate vertical strips of the round-bottom glass. Each boundary encloses
    // the same area as when upright, and the free surface stays horizontal.
    private static readonly double[] Bottom=Enumerable.Range(0,52)
        .Select(i=>144+Math.Sqrt(26*26-Math.Pow(i-25.5,2))).ToArray();
    private static double Area(double line,double sin,double cos,bool small)
    {
        double sum=0;
        for(int k=0;k<Bottom.Length;k++)
        {
            double bottom=Bottom[k]-(small?120:0);
            double cut=(line-(k-25.5)*sin)/cos;
            sum+=bottom-Math.Clamp(cut,0,bottom);
        }
        return sum;
    }
    private static double Volume(double fill,bool small)
    {
        double full=small?1:4;
        return fill/full*Area((small?50:170)-40*full,0,1,small);
    }
    private static double SpillAngle(double fill,bool small)
    {
        double volume=Volume(fill,small), low=0,high=Math.PI*.5;
        for(int k=0;k<16;k++)
        {
            double a=(low+high)*.5, sin=Math.Sin(a);
            if(Area(26*sin,sin,Math.Cos(a),small)>volume) low=a;
            else high=a;
        }
        return (low+high)*.5;
    }
    private static double SurfaceHeight(double fill,double angle,bool small)
    {
        double sin=Math.Sin(angle), cos=Math.Cos(angle);
        double low=-26, high=26*Math.Abs(sin)+(small?50:170)*cos;
        double volume=Volume(fill,small);
        for(int k=0;k<16;k++)
        {
            double mid=(low+high)*.5;
            if(Area(mid,sin,cos,small)>volume) low=mid;
            else high=mid;
        }
        return (low+high)*.5;
    }

    private void DrawGlass(DrawingContext c,int i,int height,bool selected,bool complete,int[]? sample,double delta,double angle=0,int color=-1)
    {
        bool small=sample==null && Game!.Capacity(i)==1;
        var shape=small?Mini:Body;
        double bottom=small?50:170;
        var edge=selected?Gold:complete?Green:Ice;
        if (color<0) c.DrawEllipse(Shadow,null,new Point(0,bottom+6),34,6);
        c.DrawGeometry(Glass,null,shape);
        using(c.PushGeometryClip(shape))
        {
            double fill=height+delta;
            double floor=bottom+30;
            using (c.PushTransform(Matrix.CreateRotation(-angle)))
            for(int j=0;j<Math.Ceiling(fill);j++)
            {
                bool known=sample!=null || j>=height || Game!.Known(i,j);
                int id=sample!=null ? sample[j] : j>=height ? color : Game!.Color(i,j);
                double layer=Math.Min(fill,j+1);
                double y=angle==0 ? bottom-40*layer : SurfaceHeight(layer,angle,small);
                var brush=known ? Paints[id] : Mask;
                c.DrawRectangle(brush,null,new Rect(-200,y,400,Math.Max(0,floor-y)));
                floor=y;
                c.DrawLine(new Pen(Reflection,1.4),new Point(-200,y),new Point(200,y));
                if ((!known || Labels) && j+1<=fill && Math.Abs(angle)<.12)
                {
                    var label=known?Numbers[id]:Question;
                    if(known) c.DrawEllipse(Shadow,null,new Point(0,y+19),15,15);
                    c.DrawText(label,new Point(-label.Width/2,y+19-label.Height/2));
                }
            }
            c.DrawRectangle(Shadow,null,new Rect(17,0,10,bottom));
            c.DrawRectangle(Reflection,null,new Rect(-21,3,6,bottom-13),3,3);
        }
        c.DrawGeometry(null,new Pen(edge,selected?4:2.5),shape);
        c.DrawRectangle(Brush.Parse("#758CB5"),new Pen(edge,2.5),new Rect(-30,-4,60,9),4,4);
        c.DrawLine(new Pen(Brushes.White,2),new Point(-24,-1),new Point(5,-1));
        if(complete)
        {
            using var p=c.PushTransform(Matrix.CreateTranslation(0,-19));
            c.DrawGeometry(null,new Pen(Green,4),Check);
        }
        if(selected) c.DrawEllipse(Gold,null,new Point(0,-17),6,6);
    }
}
