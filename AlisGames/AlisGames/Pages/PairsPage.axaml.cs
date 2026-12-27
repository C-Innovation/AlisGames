using System;
using System.IO;
using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AlisGames.Core;

namespace AlisGames;

public partial class PairsPage : BasePage
{
    private readonly string savePath=MagicPage.SavePath;
    private readonly Workshop save;
    private GameProfile Profile => save.Profile;
    private readonly Stopwatch watch = new();
    private readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private bool started, saveError;
    private PairRound? round;
    private int difficulty;
    private TopLevel? host;
    private readonly DispatcherTimer pause = new();
    private readonly string[] levels = ["Легко", "Средне", "Сложно"];

    public PairsPage()
    {
        InitializeComponent();
        DialogBackdrop.Bind(Panel,Resume,()=>Continue(null,new RoutedEventArgs()));
        SizeChanged+=(_,e)=>Caption.Margin=new Thickness(0,0,e.NewSize.Width>=500 ? 100 : 0,0);
        try { save = Workshop.Load(savePath); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            save = new Workshop();
            Failed();
        }
        Audio.Symbol = Profile.PairSound ? "Выключить звук" : "Включить звук";
        tick.Tick += (_,_) => UpdateScore();
        pause.Tick += (_,_) => Resolve();
        AttachedToVisualTree += (_,_) =>
        {
            host = TopLevel.GetTopLevel(this);
            if (host != null) host.BackRequested += Back;
        };
        DetachedFromVisualTree += (_,_) =>
        {
            tick.Stop();
            watch.Stop();
            pause.Stop();
            if (host != null) host.BackRequested -= Back;
        };
        Choose(null,null);
    }

    private void Failed()
    {
        saveError = true;
        Warning.Text = "Сохранение результатов недоступно";
    }
    private void Save()
    {
        if (saveError) return;
        try { save.Save(savePath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Failed(); }
    }
    private void ToggleSound(object? sender,RoutedEventArgs e)
    {
        Profile.PairSound = !Profile.PairSound;
        Audio.Symbol = Profile.PairSound ? "Выключить звук" : "Включить звук";
        Save();
        Sound("merge");
    }
    private void Sound(string key)
    {
        if (Profile.PairSound) GameAudio.Play?.Invoke(key);
    }

    private static string FormatTime(long ms) => $"{ms/60000:00}:{ms/1000%60:00}.{ms/100%10}";
    private string Best(int level) => Profile.BestMoves(level)==0 ? "Рекордов пока нет" :
        $"Рекорды   {FormatTime(Profile.BestTime(level))}   ·   Ходы  {Profile.BestMoves(level)}";

    private void Back(object? sender,RoutedEventArgs e)
    {
        e.Handled=true;
        if (Panel.IsVisible && Resume.IsVisible) Continue(null,e);
        else if (Panel.IsVisible) Home(null,e);
        else Choose(null,e);
    }

    private void Home(object? sender,RoutedEventArgs e)
    {
        if (round?.Busy == true) Resolve();
        tick.Stop();
        watch.Stop();
        IoC.Application.GoToPage(ApplicationPage.Main);
    }
    private void Continue(object? sender,RoutedEventArgs e)
    {
        Panel.IsVisible=false;
        Table.IsEnabled=true;
        if (started) { watch.Start(); tick.Start(); }
    }
    private void Replay(object? sender,RoutedEventArgs e)
    {
        if (round?.Busy == true) Resolve();
        Start(difficulty);
    }

    private void Choose(object? sender,RoutedEventArgs? e)
    {
        watch.Stop();
        tick.Stop();
        if (round?.Busy == true) Resolve();
        Panel.IsVisible=true;
        Table.IsEnabled=false;
        Again.IsVisible=round!=null;
        Resume.IsVisible=round is { Won:false };
        Title.Text = round?.Won == true ? "Все пары найдены!" : "Выберите сложность";
        Details.Text = round?.Won == true ? Score.Text : "Найдите одинаковые карты. Время пойдёт с первого переворота.";
        Options.Children.Clear();
        for (int i=0;i<3;i++)
        {
            int index=i;
            var b = new Button { HorizontalAlignment=HorizontalAlignment.Stretch,
                HorizontalContentAlignment=HorizontalAlignment.Stretch, Padding=new Thickness(16,14),
                CornerRadius=new CornerRadius(16), Background=Brush.Parse(new[]{"#166B69","#55428B","#8C416B"}[i]) };
            var row = new Grid { ColumnDefinitions=new ColumnDefinitions("*,Auto") };
            row.Children.Add(new TextBlock { Text=new string('★',i+1)+"  "+levels[i], FontSize=18, Foreground=Brushes.White, FontWeight=FontWeight.Bold });
            var count = new TextBlock { Text=new[]{"6 пар   ›","10 пар   ›","18 пар   ›"}[i], Foreground=Brushes.White, FontSize=17 };
            Grid.SetColumn(count,1);
            row.Children.Add(count);
            var stack = new StackPanel { Spacing=5 };
            stack.Children.Add(row);
            stack.Children.Add(new TextBlock { Text=Best(i), FontSize=14, Foreground=Brush.Parse("#FFF0CD") });
            b.Content=stack;
            AutomationProperties.SetName(b,levels[i]);
            b.Click += (_,_)=>Start(index);
            Options.Children.Add(b);
        }
    }

    private void Start(int level)
    {
        pause.Stop();
        started=false;
        tick.Stop();
        watch.Reset();
        difficulty=level;
        round=new PairRound(level,profile:Profile);
        Panel.IsVisible=false;
        Again.IsVisible=Table.IsEnabled=true;
        Deck.Children.Clear();
        Deck.Columns=round.Columns;
        Deck.Rows=round.Rows;
        Deck.Width=round.Columns*140;
        Deck.Height=round.Rows*158;
        for(int i=0;i<round.Count;i++)
        {
            int index=i;
            var b=new Button { Margin=new Thickness(5), Padding=new Thickness(0),
                HorizontalAlignment=HorizontalAlignment.Stretch, VerticalAlignment=VerticalAlignment.Stretch,
                HorizontalContentAlignment=HorizontalAlignment.Stretch, VerticalContentAlignment=VerticalAlignment.Stretch,
                Background=Brushes.Transparent, CornerRadius=new CornerRadius(18), Content=new CardArt() };
            b.Click+=(_,_)=>Turn(index);
            AutomationProperties.SetName(b,"Карта "+(i+1));
            Deck.Children.Add(b);
        }
        UpdateScore();
    }

    private void UpdateScore() => Score.Text=$"Пары  {round!.Found}/{round.Count/2}   ·   Ходы  {round.Moves}   ·   {FormatTime(watch.ElapsedMilliseconds)}";

    private void Face(int index)
    {
        var button=(Button)Deck.Children[index];
        int item=round!.Visible(index) ? round[index] : 0;
        ((CardArt)button.Content!).Flip(item,round.Matched(index));
        AutomationProperties.SetName(button,item==0 ? "Карта "+(index+1) : Workshop.Name(item));
    }

    private void Turn(int index)
    {
        if (Panel.IsVisible || round==null || !round.Turn(index)) return;
        if (!started) { started=true; watch.Start(); tick.Start(); }
        if (round.Busy && round[round.First]==round[round.Second] && round.Found+1==round.Count/2)
        {
            watch.Stop();
            tick.Stop();
        }
        Sound("cardFlip");
        Face(index);
        if (!round.Busy) return;
        UpdateScore();
        pause.Interval=TimeSpan.FromMilliseconds(round[round.First]==round[round.Second] ? 380 : 1000);
        pause.Start();
    }

    private void Resolve()
    {
        pause.Stop();
        if (round?.Busy!=true) return;
        int a=round.First,b=round.Second;
        bool matched=round[a]==round[b];
        int before=Profile.Stars;
        round.Resolve(watch.ElapsedMilliseconds);
        if (matched)
        {
            Sound(round.Won ? "pairWin" : "pair");
            Save();
        }
        else Sound("cardBack");
        int gained=Profile.Stars-before;
        if (gained>0 && !saveError) Confetti.ShowReward($"Задание дня  +{gained} ◈");
        Face(a);
        Face(b);
        UpdateScore();
        if (!round.Won) return;
        Choose(null,null);
        if (gained==0) Confetti.ShowReward("Отлично!");
    }
}

public sealed class CardArt : Control
{
    public int Item { get; set; }
    private bool matched;
    private double widthFactor=1;
    private readonly DispatcherTimer animation=new() { Interval=TimeSpan.FromMilliseconds(16) };
    private long start;
    private int next;
    private static readonly IBrush BackColor=Brush.Parse("#584297"), FaceColor=Brush.Parse("#FFF2C9"),
        Found=Brush.Parse("#89EDD1"), Gold=Brush.Parse("#FFDA82");
    private static readonly Pen Edge=new(Gold,3);
    private static readonly Geometry Star=Geometry.Parse("M0 -32 L8 -9 26 0 8 9 0 32 -8 9 -26 0 -8 -9Z");
    public CardArt()
    {
        animation.Tick+=(_,_) =>
        {
            double t=Math.Min(1,(Environment.TickCount64-start)/200d);
            widthFactor=Math.Max(.02,Math.Abs(Math.Cos(t*Math.PI)));
            if (t>=.5) Item=next;
            if (t>=1) animation.Stop();
            InvalidateVisual();
        };
    }
    public void Flip(int id,bool found)
    {
        matched=found;
        if (id==Item)
        {
            animation.Stop();
            widthFactor=1;
            InvalidateVisual();
            return;
        }
        next=id;
        start=Environment.TickCount64;
        animation.Start();
    }
    public override void Render(DrawingContext c)
    {
        double w=Bounds.Width,h=Bounds.Height;
        using var pos=c.PushTransform(Matrix.CreateTranslation(w/2,h/2));
        using var flip=c.PushTransform(Matrix.CreateScale(widthFactor,1));
        c.DrawRectangle(Item==0 ? BackColor : matched ? Found : FaceColor,Edge,new Rect(-w/2+2,-h/2+2,w-4,h-4),15,15);
        if (Item==0)
        {
            c.DrawRectangle(null,new Pen(Brushes.MediumPurple,2),new Rect(-w/2+9,-h/2+9,w-18,h-18),10,10);
            c.DrawGeometry(Gold,null,Star);
            c.DrawEllipse(Brushes.White,null,default(Point),5,5);
            for(int i=-1;i<=1;i+=2)
                c.DrawEllipse(Gold,null,new Point(i*w*.28,-i*h*.28),4,4);
        }
        else
        {
            double s=Math.Min(w,h)/110;
            using var icon=c.PushTransform(Matrix.CreateTranslation(-50,-50)*Matrix.CreateScale(s,s));
            MagicArt.Draw(c,Item,false);
        }
    }
}
