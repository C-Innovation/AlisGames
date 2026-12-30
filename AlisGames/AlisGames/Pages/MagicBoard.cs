using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AlisGames.Core;

namespace AlisGames;

public sealed class MagicBoard : Control
{
    private Workshop game = new();
    public Workshop Game
    {
        get => game;
        set
        {
            game.CloneCreated -= Fly;
            game = value;
            game.CloneCreated += Fly;
        }
    }
    public event Action<int>? CloneTapped;
    public int Selected { get; set; } = -1;
    public event Action<bool>? Changed;
    public event Action<int>? Redeemed;
    internal readonly IBrush?[] OrderColors=new IBrush?[128];
    private long lastTap;
    private int lastResource=-1;
    public event Action<int>? Cooling;
    public event Action? NoSpace, NoEnergy;
    public Canvas? DragLayer { get; set; }
    private ItemIcon? draggedIcon;
    public Button? StorageTarget { get; set; }
    public event Action<int>? StoreRequested;

    private bool OverStorage(PointerEventArgs e) =>
        StorageTarget is { } target && !Game.IsClone(pressed) && Game[pressed] is not (0 or Workshop.Joker) &&
        !Workshop.Source(Game[pressed]) && new Rect(target.Bounds.Size).Contains(e.GetPosition(target));

    private bool storageHighlighted;
    private object? storageTip;
    private void HighlightStorage(bool active)
    {
        if (StorageTarget is not { } target || storageHighlighted==active) return;
        storageHighlighted=active;
        if (active)
        {
            storageTip=ToolTip.GetTip(target);
            ToolTip.SetIsOpen(target,false);
            ToolTip.SetTip(target,null);
        }
        else ToolTip.SetTip(target,storageTip);
        target.BorderBrush=Brushes.Aquamarine;
        target.BorderThickness=new Thickness(active ? 3 : 0);
    }
    private int merged = -1;
    private long mergeTime;
    private IPointer? pointer;
    private Point start, position;
    private int pressed;
    private bool pressedClone;
    private bool dragging, repeated;
    private readonly Avalonia.Threading.DispatcherTimer repeat = new();

    public void CancelExpiredDrag()
    {
        if(pointer!=null && pressedClone && !Game.IsClone(pressed)) StopInput();
    }

    public void StopInput()
    {
        repeat.Stop();
        pointer?.Capture(null);
    }

    public void ResetVisuals()
    {
        StopInput();
        flights.Clear();
        fading.Clear();
        merged = Selected = -1;
        timer.Stop();
        InvalidateVisual();
    }

    private bool Emit(int index)
    {
        if (Game.NeedsMerge(Workshop.Family(Game[index]))) return false;
        if (Game.Full) { NoSpace?.Invoke(); return false; }
        if(Game.Energy==0) { NoEnergy?.Invoke(); return false; }
        int end = Game.Generate(index);
        if (end < 0) return false;
        Fly(index,end);
        if (Game.Sound) GameAudio.Play?.Invoke("spawn");
        return true;
    }

    private void RepeatTick(object? sender, EventArgs e)
    {
        if (pointer == null || dragging || Selected != pressed || !IsEffectivelyEnabled ||
            !Workshop.Source(Game[pressed]) || !Emit(pressed))
        {
            repeat.Stop();
            return;
        }
        repeated = true;
        if (!Workshop.Source(Game[pressed]) || Game.Full || Game.Energy == 0 || Game.Remaining(Workshop.Family(Game[pressed]))>0)
            repeat.Stop();
        else repeat.Interval = TimeSpan.FromMilliseconds(165);
        Changed?.Invoke(true);
    }

    private static int Index(Point p) => p.X >= 0 && p.Y >= 0 && p.X < 700 && p.Y < 900
        ? (int)(p.Y / 100) * 7 + (int)(p.X / 100) : -1;

    private long idleSince;
    private (int A,int B) hint=(-1,-1);
    internal void ResetHint()
    {
        idleSince=Environment.TickCount64;
        hint=(-1,-1);
    }

    private void CheckHint()
    {
        if(pointer!=null || IsFading || !IsEffectivelyEnabled) { ResetHint(); return; }
        if(hint.A>=0 || Environment.TickCount64-idleSince<10000) return;
        // Prefer a generator upgrade or matching pair over spending a Joker.
        for(int i=0;i<Workshop.Count;i++)
        {
            if(Game[i]==0 || Game.IsClone(i)) continue;
            for(int j=i+1;j<Workshop.Count;j++)
            {
                if(!Game.CanMerge(i,j)) continue;
                hint=(i,j);
                if(Workshop.Source(Game[i])) return;
                if(Game[i]!=Workshop.Joker && Game[j]!=Workshop.Joker) return;
            }
        }
        if(hint.A<0) idleSince=Environment.TickCount64-9000;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (pointer != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        ResetHint();
        start = e.GetPosition(this);
        pressed = Index(start);
        if (pressed < 0) return;
        pressedClone=Game.IsClone(pressed);
        pointer = e.Pointer;
        pointer.Capture(this);
        repeated = false;
        if (pressed == Selected && Workshop.Source(Game[pressed]))
        {
            repeat.Interval = TimeSpan.FromMilliseconds(390);
            repeat.Start();
        }
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (e.Pointer != pointer || Game[pressed] == 0 || pressedClone && !Game.IsClone(pressed)) return;
        position = e.GetPosition(this);
        dragging |= double.Hypot(position.X - start.X, position.Y - start.Y) > 14;
        if (dragging)
        {
            repeat.Stop();
            HighlightStorage(OverStorage(e));
            if (DragLayer is { } layer)
            {
                if (draggedIcon==null)
                {
                    int id=Game[pressed];
                    draggedIcon=new ItemIcon { Item=id, Rank=Workshop.Source(id) ? Game.Rank(Workshop.Family(id)) : 0 };
                    layer.Children.Add(draggedIcon);
                }
                // The board is scaled by a Viewbox. Measure one cell in page coordinates.
                var origin=this.TranslatePoint(default,layer);
                var corner=this.TranslatePoint(new Point(100,0),layer);
                double size=Math.Abs((corner?.X ?? 50)-(origin?.X ?? 0));
                var point=e.GetPosition(layer);
                draggedIcon.Width=draggedIcon.Height=size;
                Canvas.SetLeft(draggedIcon,Math.Clamp(point.X-size/2,0,Math.Max(0,layer.Bounds.Width-size)));
                Canvas.SetTop(draggedIcon,Math.Clamp(point.Y-size/2,0,Math.Max(0,layer.Bounds.Height-size)));
            }
        }
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        repeat.Stop();
        pointer = null;
        if (draggedIcon!=null)
        {
            DragLayer?.Children.Remove(draggedIcon);
            draggedIcon=null;
        }
        HighlightStorage(false);
        dragging = false;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (e.Pointer != pointer) return;
        int target = Index(e.GetPosition(this));
        bool drag = dragging || target != pressed;
        bool store = drag && !repeated && OverStorage(e);
        e.Pointer.Capture(null);
        if(pressedClone && !Game.IsClone(pressed)) return;
        if(pressedClone && !drag) { CloneTapped?.Invoke(pressed); return; }
        if (store) { StoreRequested?.Invoke(pressed); return; }
        if (target < 0 || repeated) return;
        bool changed = false;
        bool redeem=!drag && target==lastResource && target==Selected &&
            Workshop.IsResource(Game[target]) && Environment.TickCount64-lastTap<=550;
        lastResource=-1;
        if(redeem)
        {
            int id=Game[target];
            changed=Game.Redeem(target);
            Selected=-1;
            if(changed) Redeemed?.Invoke(id);
        }
        else if (drag)
        {
            bool pair = Game.CanMerge(pressed,target);
            changed = Game.Move(pressed, target);
            if (changed && pair)
            {
                Pop(target);
            }
            Selected = pressedClone ? -1 : changed ? target : Game[pressed] == 0 ? -1 : pressed;
        }
        else if (Workshop.Source(Game[target]))
        {
            if (Selected == target)
            {
                changed = Emit(target);
                if (!changed && Game.Energy>0 && !Game.Full && !Game.NeedsMerge(Workshop.Family(Game[target])) && Game.Remaining(Workshop.Family(Game[target])) > 0)
                    Cooling?.Invoke(Workshop.Family(Game[target]));
            }
            Selected = Game[target]==0 ? -1 : target;
        }
        else if(Workshop.IsResource(Game[target]))
        {
            lastResource=Selected=target;
            lastTap=Environment.TickCount64;
        }
        else Selected = target == Selected || Game[target] == 0 ? -1 : target;
        Changed?.Invoke(changed);
    }

    public void Pop(int target)
    {
        merged = target;
        mergeTime = Environment.TickCount64;
        timer.Start();
        if (Game.Sound) GameAudio.Play?.Invoke(Workshop.Source(Game[target]) ? "upgrade" : "merge");
    }

    private static readonly IBrush[] Tiles = [Brush.Parse("#453765"), Brush.Parse("#514075")];
    private static readonly Pen Active = new(Brush.Parse("#FFD574"), 5);
    private static readonly Pen Arrow=new(Brushes.Gold,4);
    private static readonly Pen Pair = new(Brush.Parse("#76EBD4"), 4);

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brush.Parse("#30264E"), null, new Rect(Bounds.Size), 20, 20);
        CheckHint();
        int focus = dragging ? pressed : Selected;
        for (int i = 0; i < Workshop.Count; i++)
        {
            using var offset = context.PushTransform(Matrix.CreateTranslation(i % 7 * 100, i / 7 * 100));
            int id = Game[i];
            bool match = focus >= 0 && Game.CanMerge(focus,i);
            var pen = i == focus || dragging && Index(position) == i ? Active : match ? Pair : null;
            context.DrawRectangle((Game.IsClone(i) ? null : OrderColors[id]) ?? Tiles[i % 2], pen, new Rect(4, 4, 92, 92), 15, 15);
            double breath=1;
            if(i==hint.A || i==hint.B)
            {
                double pulse=.5+.5*Math.Sin((Environment.TickCount64-idleSince)*.0024);
                breath=.88+.12*pulse;
                using var glow=context.PushOpacity(.24+.27*pulse);
                context.DrawRectangle(Brush.Parse("#28FFCB58"),new Pen(Brushes.Gold,2+1.5*pulse),new Rect(5,5,90,90),15,15);
            }
            if (id != 0 && !(dragging && pressed == i) && !flights.Exists(f => f.To == i && f.Id == id))
            {
                using var breathe=context.PushTransform(Matrix.CreateTranslation(-50,-50)*
                    Matrix.CreateScale(breath,breath)*Matrix.CreateTranslation(50,50));
                bool generator=Workshop.Source(id);
                double phase=Environment.TickCount64*.001+i*2.399;
                if(generator)
                {
                    using var pulse=context.PushOpacity(.65+.3*Math.Sin(phase*2.4));
                    context.DrawRectangle(Aura,null,new Rect(4,4,92,92),15,15);
                }
                double elapsed = (Environment.TickCount64 - mergeTime) / 480d;
                if (merged == i && elapsed < 1)
                {
                    double s = 1 + .29 * Math.Sin(Math.PI * elapsed * 2) * (1-elapsed);
                    using var pop = context.PushTransform(Matrix.CreateTranslation(-50,-50) *
                        Matrix.CreateScale(s,s) * Matrix.CreateTranslation(50,50));
                    MagicArt.Draw(context,id,true,generator ? Game.Rank(Workshop.Family(id)) : 0);
                    for (int k=0; k<9; k++)
                    {
                        double a = k * Math.Tau / 9 + elapsed;
                        double r = 18 + 35 * elapsed, size = 6 * (1-elapsed);
                        context.DrawEllipse(k%2 == 0 ? Brushes.Gold : Brushes.White, null,
                            new Point(50+r*Math.Cos(a),50+r*Math.Sin(a)), size,size);
                    }
                }
                else MagicArt.Draw(context, id, true, Workshop.Source(id) ? Game.Rank(Workshop.Family(id)) : 0);
                if (Game.IsClone(i))
                {
                    context.DrawEllipse(Brush.Parse("#584FEFFF"),new Pen(Brushes.Aquamarine,3),new Point(50,48),44,44);
                    context.DrawRectangle(Brushes.MidnightBlue,null,new Rect(20,66,60,27),10,10);
                    var text = new FormattedText(Game.SecondsLeft(i)+"с",System.Globalization.CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,new Typeface(FontFamily.Default),20,Brushes.Aquamarine);
                    context.DrawText(text,new Point(50-text.Width/2,66));
                }
                else if (generator)
                {
                    if(id is Workshop.Box or Workshop.ResourceBox)
                    {
                        context.DrawRectangle(Brushes.MidnightBlue,null,new Rect(25,72,43,26),9,9);
                        var count=new FormattedText(Game.Charges(i).ToString(),System.Globalization.CultureInfo.InvariantCulture,
                            FlowDirection.LeftToRight,new Typeface(FontFamily.Default),20,Brushes.Aquamarine);
                        context.DrawText(count,new Point(46-count.Width/2,72));
                    }
                    else DrawCharges(context,Workshop.Family(id));
                    DrawDust(context,phase);
                }
            }
        }
        DrawFlights(context);
        DrawFading(context);
        if (dragging && draggedIcon==null && Game[pressed]!=0)
        {
            using var offset = context.PushTransform(Matrix.CreateTranslation(position.X - 50, position.Y - 50));
            MagicArt.Draw(context, Game[pressed],true,Workshop.Source(Game[pressed]) ? Game.Rank(Workshop.Family(Game[pressed])) : 0);
        }
    }


    private static readonly RadialGradientBrush Aura=new()
    {
        GradientStops=new GradientStops {
            new(Color.Parse("#FFFFF4C1"),0), new(Color.Parse("#D89D6BFF"),.68),
            new(Color.Parse("#607FFBFF"),1) }
    };
    private static readonly Geometry Spark=Geometry.Parse("M0 -5 Q.6 -.6 4 0 Q.6 .6 0 5 Q-.6 .6 -4 0 Q-.6 -.6 0 -5Z");
    private static void DrawDust(DrawingContext c,double phase)
    {
        for(int k=0;k<12;k++)
        {
            double t=(phase*(.42+.05*(k%4))+k*.618)%1;
            double x=12+(k*31%77)+5*Math.Sin(phase*2+k);
            double y=88-83*t, size=Math.Sin(Math.PI*t);
            using var opacity=c.PushOpacity(size);
            var color=k%2==0 ? Brushes.Aquamarine : Brushes.Gold;
            c.DrawEllipse(color,null,new Point(x,y),1.9*size,1.9*size);
            if(k%3==0)
            {
                using var offset=c.PushTransform(Matrix.CreateTranslation(x,y));
                c.DrawGeometry(Brushes.White,null,Spark);
            }
        }
    }

    private void DrawCharges(DrawingContext c, int f)
    {
        if(Game.NeedsMerge(f))
        {
            c.DrawRectangle(null,new Pen(Brushes.Gold,3),new Rect(5,5,90,90),14,14);
            c.DrawRectangle(Brushes.MidnightBlue,null,new Rect(20,76,38,20),9,9);
            c.DrawLine(Arrow,new Point(28,90),new Point(39,81));
            c.DrawLine(Arrow,new Point(50,90),new Point(39,81));
            return;
        }
        int left = Game.Remaining(f);
        if (left == 0)
        {
            c.DrawRectangle(Brushes.MidnightBlue,null,new Rect(10,86,50,6),3,3);
            c.DrawRectangle(Brushes.Aquamarine,null,new Rect(10,86,50d*Game.Available(f)/Game.Capacity(f),6),3,3);
            return;
        }
        c.DrawRectangle(Brush.Parse("#C01D153E"),null,new Rect(4,4,92,92),15,15);
        double phase = Environment.TickCount64 / 320d;
        for (int n=0; n<24; n++)
        {
            double angle = n*Math.Tau/24 - Math.PI/2;
            var p = new Point(50+32*Math.Cos(angle),50+32*Math.Sin(angle));
            double radius = 3.2 + 1.2*Math.Cos(angle-phase);
            c.DrawEllipse(n*Game.Cooldown(f)<24*left ? Brushes.Gold : Brushes.SlateGray,null,p,radius,radius);
        }
        c.DrawLine(new Pen(Brushes.White,4),new Point(50,50),new Point(50+20*Math.Sin(phase),50-20*Math.Cos(phase)));
        c.DrawEllipse(Brushes.Gold,null,new Point(50,50),5,5);
        cooling = true;
        timer.Start();
    }

    private record Fading(int Cell,int Item,long Start);
    private readonly System.Collections.Generic.List<Fading> fading=new();
    public bool IsFading => fading.Count>0;
    public event Action? FadeFinished;
    private const int FadeDuration=480;

    // Capture only successful transactions. A level-up may immediately fill a
    // consumed cell with a generator, so compare IDs instead of testing for zero.
    public bool Consume(Func<bool> transaction)
    {
        var before=new int[Workshop.Count];
        for(int i=0;i<before.Length;i++) before[i]=Game[i];
        if(!transaction()) return false;
        long start=Environment.TickCount64;
        for(int i=0;i<before.Length;i++)
            if(before[i]!=0 && Game[i]!=before[i])
            {
                fading.Add(new(i,before[i],start));
                start+=55;
            }
        timer.Start();
        InvalidateVisual();
        return true;
    }

    private void DrawFading(DrawingContext c)
    {
        long now=Environment.TickCount64;
        foreach(var item in fading)
        {
            double t=Math.Clamp((now-item.Start)/(double)FadeDuration,0,1);
            double scale=1+.16*Math.Sin(Math.PI*t)-t*t;
            double x=item.Cell%7*100+50, y=item.Cell/7*100+50-24*t;
            using var opacity=c.PushOpacity(1-t*t);
            if(scale>.01)
            {
                using var move=c.PushTransform(Matrix.CreateTranslation(-50,-50)*
                    Matrix.CreateScale(scale,scale)*Matrix.CreateTranslation(x,y));
                MagicArt.Draw(c,item.Item);
            }
            for(int j=0;j<10;j++)
            {
                double a=j*Math.Tau/10+t, radius=24+39*t, s=5*Math.Sin(Math.PI*t);
                c.DrawEllipse(j%2==0 ? Brushes.Gold : Brushes.Aquamarine,null,
                    new Point(x+radius*Math.Cos(a),y+radius*Math.Sin(a)),s,s);
            }
        }
    }

    private bool cooling;
    private record Flight(int From, int To, int Id, long Start);
    private readonly System.Collections.Generic.List<Flight> flights = new();
    private readonly Avalonia.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    public MagicBoard()
    {
        game.CloneCreated += Fly;
        repeat.Tick += RepeatTick;
        var ambient=new Avalonia.Threading.DispatcherTimer { Interval=TimeSpan.FromMilliseconds(40) };
        ambient.Tick+=(_,_)=> { if(!timer.IsEnabled && IsEffectivelyVisible && IsEffectivelyEnabled) InvalidateVisual(); };
        AttachedToVisualTree+=(_,_)=>{ ResetHint(); ambient.Start(); };
        DetachedFromVisualTree += (_,_) => { ambient.Stop(); ResetVisuals(); };
        timer.Tick += (_, _) =>
        {
            flights.RemoveAll(f => Environment.TickCount64 - f.Start >= 370 || Game[f.To] != f.Id);
            if (Environment.TickCount64 - mergeTime >= 480) merged = -1;
            if(fading.RemoveAll(item=>Environment.TickCount64-item.Start>=FadeDuration)>0 && !IsFading)
                FadeFinished?.Invoke();
            if (flights.Count == 0 && merged < 0 && !cooling && !IsFading) timer.Stop();
            cooling = false;
            InvalidateVisual();
        };
    }

    private void Fly(int from, int to)
    {
        flights.Add(new(from, to, Game[to], Environment.TickCount64));
        timer.Start();
    }

    private void DrawFlights(DrawingContext c)
    {
        foreach (var f in flights)
        {
            double t = Math.Clamp((Environment.TickCount64 - f.Start) / 370d, 0, 1);
            double u = 1 - (1 - t) * (1 - t);
            double x = 100 * (f.From % 7 * (1-u) + f.To % 7 * u);
            double y = 100 * (f.From / 7 * (1-u) + f.To / 7 * u);
            double arc = Math.Sin(Math.PI * t);
            using var p = c.PushTransform(Matrix.CreateTranslation(x + 50, Math.Max(0, y - arc * 85) + 50));
            double s = .5 + .5 * u + .25 * arc;
            using var scale = c.PushTransform(Matrix.CreateScale(s,s));
            using var origin = c.PushTransform(Matrix.CreateTranslation(-50,-50));
            MagicArt.Draw(c, f.Id);
        }
    }
}
