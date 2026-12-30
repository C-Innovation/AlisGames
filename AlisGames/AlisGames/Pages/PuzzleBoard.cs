using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AlisGames.Core;

namespace AlisGames;

public sealed class PuzzleBoard:Control
{
    PuzzleGame g=null!;
    IImage art=null!;
    Geometry[] outlines=[];
    int[] order=[];
    int held=-1,box;
    readonly (double zoom,Vector pan)[] views=new (double,Vector)[4];
    bool initialFit;
    Point start;
    Vector pan,delta;
    IPointer? pointer,second;
    Point other;
    double zoom=1;
    public event Action<bool>? Changed;
    double W=>Bounds.Width;
    double H=>Math.Max(1,Bounds.Height-47);
    double Ratio=>art.Size.AspectRatio/1.5;
    double unit=48;
    double Cell=>unit*zoom;
    double X=>Cell*Ratio;
    Point Center(int i)=>new(W/2+(g.Parts[i].X+i%g.Columns)*X+pan.X,
                                  H/2+(g.Parts[i].Y+i/g.Columns)*Cell+pan.Y);
    static readonly IBrush Table=Brush.Parse("#1B203C"),Tray=Brush.Parse("#392F58"),Selected=Brush.Parse("#137F77");
    static readonly Pen Edge=new(Brush.Parse("#C6221936"),1.45),Rim=new(Brush.Parse("#99FFFFFF"),.9);
    static readonly IBrush Shadow=Brush.Parse("#850F0A26");
    readonly Dictionary<string,FormattedText> labels=new();
    void Text(DrawingContext c,string text,Point center)
    {
        if(!labels.TryGetValue(text,out var label))
            labels[text]=label=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.Bold),14,Brushes.White);
        c.DrawText(label,center-new Vector(label.Width/2,label.Height/2));
    }
    public PuzzleBoard()
    {
        ClipToBounds=true;
        SizeChanged+=(_,_)=>{if(initialFit && W>1 && H>1) Fit();};
    }
    public void Set(PuzzleGame game,IImage image)
    {
        g=game; art=image; box=0; Array.Clear(views); initialFit=true; pan=default;
        zoom=1;
        order=Enumerable.Range(0,g.Parts.Length).ToArray();
        outlines=order.Select(Outline).ToArray();
        if(W>1 && H>1) Fit();
        InvalidateVisual();
    }
    Point ViewCenter=>new(W/2,H/2);
    public void Zoom(double factor)=>ZoomAt(factor,ViewCenter,ViewCenter);
    void ZoomAt(double factor,Point before,Point after)
    {
        initialFit=false;
        double next=Math.Clamp(zoom*factor,.04,16);
        pan=(after-ViewCenter)-(before-ViewCenter-pan)*(next/zoom);
        zoom=next;
        InvalidateVisual();
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        var point=e.GetPosition(this);
        if(g==null || !g.Active || pointer!=null || point.Y>=H || e.Delta.Y==0) return;
        ZoomAt(Math.Pow(1.18,e.Delta.Y),point,point);
        e.Handled=true;
    }
    public void Fit()
    {
        if(!g.Active || W<=1 || H<=1) return;
        initialFit=false;
        var visible=order.Where(i=>g.Parts[i].Box==box).ToArray();
        if(visible.Length==0) { zoom=1; pan=default; InvalidateVisual(); return; }
        double left=visible.Min(i=>g.Parts[i].X+i%g.Columns),right=visible.Max(i=>g.Parts[i].X+i%g.Columns);
        double top=visible.Min(i=>g.Parts[i].Y+i/g.Columns),bottom=visible.Max(i=>g.Parts[i].Y+i/g.Columns);
        zoom=1;
        zoom=Math.Clamp(Math.Min(W/((right-left+1.7)*X),H/((bottom-top+1.7)*Cell)),.04,16);
        if(box!=0) zoom=Math.Min(zoom,80/unit);
        pan=new Vector(-(left+right)*X/2,-(top+bottom)*Cell/2);
        InvalidateVisual();
    }

    // Edges are traversed clockwise. Neighbours use opposite signs on the same seam.
    Geometry Outline(int i)
    {
        var path=new StreamGeometry();
        using var ctx=path.Open();
        ctx.BeginFigure(new Point(-50,-50),true);
        void Side(double x,double y,int dx,int dy,int sign)
        {
            Point At(double a,double b=0)=>new(x+dx*a+dy*b*sign,y+dy*a-dx*b*sign);
            if(sign!=0)
            {
                ctx.CubicBezierTo(At(20),At(46,-7),At(40,5));
                ctx.CubicBezierTo(At(25,30),At(75,30),At(60,5));
                ctx.CubicBezierTo(At(54,-7),At(80),At(100));
            }
            else ctx.LineTo(At(100));
        }
        int Dir(int id)=>new Random(id*7919+g.ImageId).Next(2)*2-1;
        int n=g.Columns;
        Side(-50,-50,1,0,i<n ? 0 : -Dir(i-n));
        Side(50,-50,0,1,i%n==n-1 ? 0 : Dir(i+700));
        Side(50,50,-1,0,i+n>=g.Parts.Length ? 0 : Dir(i));
        Side(-50,50,0,-1,i%n==0 ? 0 : -Dir(i-1+700));
        ctx.EndFigure(true);
        return path;
    }
    void Draw(DrawingContext c,int i,Point p,double w,double h)
    {
        if(p.X< -w || p.X>W+w || p.Y< -h || p.Y>Bounds.Height+h) return;
        var shape=outlines[i];
        using var local=c.PushTransform(Matrix.CreateScale(w/100,h/100)*Matrix.CreateTranslation(p.X,p.Y));
        using(c.PushTransform(Matrix.CreateTranslation(1,3))) c.DrawGeometry(Shadow,null,shape);
        using(c.PushGeometryClip(shape))
            c.DrawImage(art,new Rect(-50-100*(i%g.Columns),-50-100*(i/g.Columns),100*g.Columns,100*g.Rows));
        c.DrawGeometry(null,Edge,shape);
        using(c.PushTransform(Matrix.CreateTranslation(0,1))) c.DrawGeometry(null,Rim,shape);
    }

    void Switch(int target)
    {
        views[box]=(zoom,pan);
        box=target;
        (zoom,pan)=views[box];
        if(zoom==0) Fit();
        InvalidateVisual();
    }
    public Point PieceCenter(int index)=>Center(index);
    public override void Render(DrawingContext c)
    {
        c.DrawRectangle(Table,null,new Rect(Bounds.Size),16,16);
        if(g==null || !g.Active) return;
        if(H>150)
        {
            double pitch=Math.Clamp(Cell,32,64);
            for(double x=W/2%pitch+pan.X%pitch;x<W;x+=pitch)
                for(double y=H/2%pitch+pan.Y%pitch;y<H;y+=pitch)
                    c.DrawEllipse(Tray,null,new Point(x,y),1,1);
        }
        int heldGroup=held<0 ? -1 : g.Parts[held].Group;
        using(c.PushClip(new Rect(0,0,W,H)))
        {
            foreach(int i in order)
                if(g.Parts[i].Box==box && g.Parts[i].Group!=heldGroup) Draw(c,i,Center(i),X,Cell);
            if(box!=0 && !g.Parts.Any(p=>p.Box==box)) Text(c,"Пока пусто",new(W/2,H/2));
        }
        if(box!=0)
        {
            c.DrawRectangle(Selected,null,new Rect(2,H+3,W-4,40),11,11);
            Text(c,$"Бокс {box}    ·    ↩  Вернуть на поле",new(W/2,H+23));
        }
        else
        for(int n=1;n<=3;n++)
        {
            c.DrawRectangle(n==box ? Selected : Tray,null,new Rect((n-1)*W/3+2,H+3,Math.Max(1,W/3-4),40),11,11);
            Text(c,(W<360 ? "№" : "Бокс ")+n+"  ·  "+g.Parts.Count(p=>p.Box==n),new((n-.5)*W/3,H+23));
        }
        if(box!=0)
        {
            c.DrawRectangle(Selected,null,new Rect(W-44,2,42,36),10,10);
            Text(c,"✕",new(W-23,20));
        }
        if(held>=0)
            foreach(int i in order)
                if(g.Parts[i].Group==heldGroup) Draw(c,i,Center(i)+delta,X,Cell);
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(pointer?.Type==PointerType.Touch && e.Pointer.Type==PointerType.Touch &&
            second==null && pointer!=e.Pointer)
        {
            held=-1;
            other=e.GetPosition(this);
            second=e.Pointer;
            second.Capture(this);
            e.Handled=true;
            InvalidateVisual();
            return;
        }
        if(!g.Active || pointer!=null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        start=e.GetPosition(this);
        if(box!=0 && start.X>=W-44 && start.Y<38) { Switch(0); return; }
        if(start.Y>=H)
        {
            int n=Math.Clamp((int)(start.X*3/W)+1,1,3);
            if(box!=0)
            {
                bool any=g.Parts.Any(p=>p.Box==box);
                g.EmptyBox(box);
                Switch(0);
                if(any) Fit();
                Changed?.Invoke(false);
            }
            else Switch(n);
            return;
        }
        delta=default;
        for(int j=order.Length-1;j>=0;j--)
        {
            int i=order[j];
            if(g.Parts[i].Box!=box) continue;
            Point center=Center(i); double scale=Cell;
            var d=start-center;
            if(!outlines[i].FillContains(new Point(d.X*100/(scale*Ratio),d.Y*100/scale))) continue;
            held=i;

            break;
        }

        pointer=e.Pointer; pointer.Capture(this); e.Handled=true;
        InvalidateVisual();
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if(second!=null && (e.Pointer==pointer || e.Pointer==second))
        {
            double distance=((Vector)(other-start)).Length;
            var center=start+(other-start)*.5;
            if(e.Pointer==pointer) start=e.GetPosition(this); else other=e.GetPosition(this);
            double next=((Vector)(other-start)).Length;
            if(distance>4 && next>4) ZoomAt(next/distance,center,start+(other-start)*.5);
            e.Handled=true;
            return;
        }
        if(pointer!=e.Pointer) return;
        var p=e.GetPosition(this);
        if(held<0) pan+=p-start; else delta+=p-start;
        start=p;
        InvalidateVisual();
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if(e.Pointer==second) second=null;
        else if(e.Pointer==pointer)
        {
            pointer=second; start=other; second=null;
        }
        held=-1;
        InvalidateVisual();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if(second!=null && (e.Pointer==pointer || e.Pointer==second))
        {
            e.Pointer.Capture(null);
            e.Handled=true;
            return;
        }
        if(pointer!=e.Pointer) return;
        var p=e.GetPosition(this);
        int id=held;
        held=-1; pointer=null; e.Pointer.Capture(null);
        if(id>=0)
        {
            bool joined=false;
            var piece=g.Parts[id];
            if(p.Y>=H && p.Y<=Bounds.Height && p.X>=0 && p.X<W)
            {
                int target=box==0 ? (int)(p.X*3/W)+1 : 0;
                g.Store(id,target);
                if(target!=0) views[target]=default;
                else
                {
                    Switch(0);
                    pan-=Center(id)-new Point(W/2,H/2);
                }
            }
            else if(p.Y>=0 && p.Y<H && p.X>=0 && p.X<W)
            {
                int group=piece.Group;
                order=order.OrderBy(i=>g.Parts[i].Group==group).ToArray();
                delta+=p-start;
                joined=g.Drop(id,piece.X+delta.X/X,piece.Y+delta.Y/Cell,box);
            }
            Changed?.Invoke(joined);
        }
        InvalidateVisual();
    }
}
