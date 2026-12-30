using System;
using System.IO;
using AlisGames.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace AlisGames;

public partial class CrystalsPage : BasePage
{
    private readonly Workshop save;
    private readonly string path;
    private Crystals G=>save.Crystals;
    private bool failed;
    private TopLevel? host;
    private int shown,starsBefore;
    private long progressStart;
    private double progressFrom;
    private readonly DispatcherTimer clock=new() { Interval=TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer progress=new() { Interval=TimeSpan.FromMilliseconds(16) };
    private static readonly string[] Names=["","Цветок","Звезда","Призма"];
    private static readonly string[] Effects=["","кристалл и всех его соседей","весь ряд и столбец","все камни выбранного цвета"];
    private const string DefaultHint="Поменяйте соседние камни местами. Соберите три одного цвета.";

    public CrystalsPage() : this(MagicPage.SavePath) { }
    public CrystalsPage(string file)
    {
        InitializeComponent();
        DialogBackdrop.Bind(Shade,Cancel,()=>Close(null,new RoutedEventArgs()));
        GameLayout.Adapt(this,Surface);
        path=file;
        try { save=Workshop.Load(file); }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            save=new Workshop();
            failed=true;
        }
        Board.Game=G;
        Board.Move+=Play;
        Board.ProgressChanged+=value=>{
            shown=value;
            if(G.GoalTotal>0) Targets.Child=GoalStrip(G.Level,true);
            progressStart=Environment.TickCount64;
            progressFrom=Meter.Value;
            progress.Start();
            Update();
        };
        Board.Finished+=()=>{
            Tools.IsEnabled=true;
            Hint.Text=G.ShieldsRemoved<G.ShieldTarget ? "Щит снимают особые камни и соседние ряды того же цвета." :
                G.Progress>=G.Target && !G.ColorsDone ? "Осталось собрать камни отмеченных цветов." : DefaultHint;
            Update();
            if(save.Profile.Stars>starsBefore) Notice.ShowReward($"Задания дня  +{save.Profile.Stars-starsBefore} ◈");
            if(G.Won)
            {
                if(G.Sound) GameAudio.Play?.Invoke("crystalWin");
                Victory();
            }
        };
        progress.Tick+=(_,_)=>{
            double t=Math.Clamp((Environment.TickCount64-progressStart)/340d,0,1);
            double end=Math.Min(shown,G.Target);
            Meter.Value=progressFrom+(end-progressFrom)*(1-Math.Pow(1-t,3));
            Meter.Animate(t);
            if(t>=1) progress.Stop();
        };
        clock.Tick+=(_,_)=>{ G.Recover(); Update(); };
        AttachedToVisualTree+=(_,_)=>{
            host=TopLevel.GetTopLevel(this);
            if(host!=null) host.BackRequested+=Back;
            clock.Start();
        };
        DetachedFromVisualTree+=(_,_)=>{
            clock.Stop();
            progress.Stop();
            if(host!=null) host.BackRequested-=Back;
        };
        foreach(var power in new[]{CrystalPower.Flower,CrystalPower.Star,CrystalPower.Prism})
        {
            var row=new StackPanel { Orientation=Orientation.Horizontal,Spacing=5 };
            var label=new StackPanel();
            label.Children.Add(new TextBlock { Text=Names[(int)power],FontWeight=FontWeight.Bold });
            label.Children.Add(new TextBlock { Text=$"◆ {Crystals.Price(power)}",Foreground=Brushes.Aquamarine });
            row.Children.Add(new PowerIcon(power));
            row.Children.Add(label);
            var button=new Button { Content=row,Width=116,Height=64,Name=power.ToString() };
            button.Click+=(_,_)=>Choose(power);
            Tools.Children.Add(button);
        }
        Start();
    }

    private sealed class PowerIcon : Control
    {
        private readonly CrystalPower kind;
        public PowerIcon(CrystalPower kind) { this.kind=kind; Width=Height=36; }
        public override void Render(DrawingContext c)=>CrystalCover.Gem(c,5+(int)kind,18,18,36);
    }

    private void Start()
    {
        Board.Clear();
        progress.Stop();
        Meter.Animate(1);
        Targets.IsVisible=G.GoalTotal>0;
        Targets.Child=GoalStrip(G.Level,true);
        shown=G.Progress;
        Meter.Maximum=G.Target;
        Meter.Value=Math.Min(shown,G.Target);
        Hint.Text=G.Level switch
        {
            5=>"Новый цвет! В поле начнут появляться голубые капли.",
            10=>"Щиты неподвижны. Соберите рядом ряд того же цвета или примените особый камень.",
            _ when G.ShieldTarget>0=>"Щит снимают особые камни и соседние ряды того же цвета.",
            _ when G.GoalTotal>0=>"Соберите общее количество и отмеченные цвета.",
            _=>DefaultHint
        };
        Update();
        if(G.Won) Victory();
        else if(G.NewShields.Count>0) Flight.Start(Level,Board,G.NewShields.ToArray(),CrystalPower.None);
    }

    private void Update()
    {
        Currency.Set(Wallet,$"◆ {G.Gems}");
        Stars.Content=$"◈ {save.Profile.Stars}";
        Energy.Content=$"ϟ {G.Energy}/{G.MaxEnergy}";
        Level.Content=$"Уровень {G.Level}  ·  ◆ {G.Reward}  ›";
        Total.Text=$"{shown} / {G.Target}";
        Audio.Symbol=G.Sound ? "Выключить звук" : "Включить звук";
        if(failed) Hint.Text="Сохранение недоступно. Изменения не записываются.";
    }

    private void Commit()
    {
        if(!failed)
        {
            try { save.Save(path); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { failed=true; }
        }
        Update();
    }

    private void Choose(CrystalPower power)
    {
        if(Board.Busy || Flight.Active || failed) return;
        int cost=Crystals.Price(power);
        if(G.Gems<cost) { Notice.ShowNotice("Не хватает алмазов"); return; }
        Show(Names[(int)power]);
        Body.Children.Add(new PowerIcon(power) { HorizontalAlignment=HorizontalAlignment.Center });
        Say($"Случайный обычный камень станет особым и сохранит цвет. Нажмите на него, чтобы убрать {Effects[(int)power]}.");
        ButtonFor($"Купить за {cost} ◆",()=>{
            int cell=G.BuyPower(power);
            if(cell<0) { Notice.ShowNotice("Нет обычных камней"); return; }
            Flight.Start(Tools.Children[(int)power-1],Board,[cell],power);
            Hint.Text="Особый камень подсвечен. Активируйте его, когда захотите.";
            Commit();
        });
    }

    private void Play(int a,int b)
    {
        if(Board.Busy || Flight.Active || Shade.IsVisible || (uint)b>=Crystals.Count ||
            Crystals.Shielded(G[a]) || Crystals.Shielded(G[b])) return;
        starsBefore=save.Profile.Stars;
        Board.Clear();
        if(!G.Play(a,b))
        {
            if(G.Energy>0) Board.AnimateReturn(a,b);
            Hint.Text=G.Energy==0 ? "Энергия восстанавливается по одной каждые 5 минут." : "Нужен ряд из трёх. Энергия сохранена.";
            return;
        }
        Tools.IsEnabled=false;
        Hint.Text="Собираем кристаллы…";
        Commit();
        Board.Animate(a,b);
    }

    private void Back(object? sender,RoutedEventArgs e)
    {
        e.Handled=true;
        if(Shade.IsVisible && Cancel.IsVisible) Close(sender,e);
        else Home(sender,e);
    }
    private void Home(object? sender,RoutedEventArgs e)=>IoC.Application.GoToPage(ApplicationPage.Main);
    private void Close(object? sender,RoutedEventArgs e)
    {
        Shade.IsVisible=false;
        Legend.Content=null;
        Legend.IsVisible=false;
        Body.Children.Clear();
        Surface.IsEnabled=true;
        Board.ResetHint();
    }

    private void Show(string title)
    {
        Board.Clear();
        Hint.Text=DefaultHint;
        Legend.Content=null;
        Legend.IsVisible=false;
        Body.Children.Clear();
        Scroll.Offset=default;
        Title.Text=title;
        Shade.IsVisible=true;
        Cancel.IsVisible=true;
        Surface.IsEnabled=false;
    }
    private void Say(string message)=>Body.Children.Add(new TextBlock { Text=message,TextWrapping=TextWrapping.Wrap,FontSize=16 });
    private void ButtonFor(string caption,Action run,bool enabled=true)
    {
        var btn=new Button { Content=caption,HorizontalAlignment=HorizontalAlignment.Stretch,
            Background=Brush.Parse("#13786F"),IsEnabled=enabled };
        btn.Click+=(_,e)=>{ Close(null,e); run(); };
        Body.Children.Add(btn);
    }
    private void Victory()
    {
        Show(G.Level==200 ? "Все 200 уровней пройдены!" : $"Уровень {G.Level} пройден!");
        Cancel.IsVisible=false;
        Say($"Собрано {G.Progress} из {G.Target}. Награда +{G.Reward} ◆");
        if(G.Bonus>0) Say($"Сверх цели +{G.Bonus} ◆ и +5 ϟ");
        if(G.Level<200) Say($"На новом уровне +5 ϟ, предел энергии {G.MaxEnergy+5}.");
        if(G.Level<200) ButtonFor("Следующий уровень",()=>{ if(G.Next()) { Commit(); Start(); } });
        else ButtonFor("Повторить уровень 200",()=>{ G.ReplayFinal(); Commit(); Start(); });
    }
    private void BuyEnergy(object? sender,RoutedEventArgs e)
    {
        if(Board.Busy || Flight.Active || failed) return;
        Show("Купить энергию?");
        Say($"1 ϟ за 5 ◆. Баланс {G.Gems} ◆");
        int max=Math.Min(300,G.Gems/Crystals.EnergyPrice);
        if(max==0) { Say("Не хватает алмазов."); return; }
        var amount=new Slider { Minimum=1,Maximum=Math.Max(2,max),Value=1,TickFrequency=1,IsSnapToTickEnabled=true };
        var label=new TextBlock { FontSize=18,Foreground=Brushes.Gold };
        void Refresh() => label.Text=$"+{amount.Value:0} ϟ   ·   {amount.Value*Crystals.EnergyPrice:0} ◆";
        amount.ValueChanged+=(_,_)=>Refresh();
        Refresh();
        Body.Children.Add(label);
        if(max>1) Body.Children.Add(amount);
        ButtonFor("Купить",()=>{
            if(G.BuyEnergy((int)amount.Value)) { Commit(); Notice.ShowNotice($"+{amount.Value:0} ϟ"); }
        });
    }

    private void Reset(object? sender,RoutedEventArgs e)
    {
        if(Board.Busy || Flight.Active || failed) return;
        Show("Начать с первого уровня?");
        Say("Поле и прогресс «Кристаллов» будут сброшены. У вас будет 50 энергии и 250 ◆. Отменить сброс нельзя.");
        Say("Особые алмазы, пароль, задания дня и другие игры сохранятся.");
        ButtonFor("Начать заново",()=>{ G.Reset(); Start(); Commit(); });
    }

    private void Toggle(object? sender,RoutedEventArgs e) { G.Sound=!G.Sound; Commit(); if(G.Sound) GameAudio.Play?.Invoke("crystalMatch"); }
    private void Trade(object? sender,RoutedEventArgs e)
    {
        if(Board.Busy) return;
        Show("Обмен особого алмаза");
        Say($"У вас {save.Profile.Stars} ◈. Обмен действует только в «Кристаллах».");
        ButtonFor("1 ◈   →   100 ◆",()=>{ if(G.Exchange()) Commit(); },!failed && save.Profile.Stars>0);
    }
    private void Refill(object? sender,RoutedEventArgs e)
    {
        if(Board.Busy || Flight.Active || failed) return;
        Show(save.HasPassword ? "Пополнение кристаллов" : "Задайте родительский пароль");
        Body.Children.Add(new ParentForm(save,ApplicationPage.Crystals,result=>{
            Close(sender,e);
            if(result==null) { Notice.ShowNotice("Неверный пароль"); return; }
            Commit();
            if(result.Length==0) Refill(sender,e);
            else Notice.ShowNotice(result);
        }));
    }
    private void Levels(object? sender,RoutedEventArgs e)
    {
        if(G.Won && !Shade.IsVisible) { Victory(); return; }
        if(Board.Busy) return;
        Show("Награды уровней");
        Legend.IsVisible=true;
        var legend=new StackPanel { Spacing=8 };
        legend.Children.Add(new TextBlock {
            Text="За каждый лишний камень +1 ◆. За превышение цели ещё +5 ϟ. При переходе +5 ϟ к запасу и пределу.",
            TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Lavender });
        legend.Children.Add(LevelRow(0));
        Legend.Content=legend;
        for(int n=1;n<=Crystals.LastLevel;n++) Body.Children.Add(LevelRow(n));
        // Leave one completed row in view to give context to the current goal.
        Dispatcher.UIThread.Post(()=>{
            if(Legend.Content==legend)
                Scroll.Offset=new Vector(0,Body.Children[Math.Max(0,G.Level-2)].Bounds.Y);
        },DispatcherPriority.Loaded);
    }

    private sealed class TargetIcon(int color) : Control
    {
        public override void Render(DrawingContext c)
        {
            if(color==0) CrystalBoard.ShieldIcon(c,Bounds.Width/2,Bounds.Height/2,Bounds.Width/96);
            else CrystalCover.Gem(c,color-1,Bounds.Width/2,Bounds.Height/2,Bounds.Width);
        }
    }

    private int GoalTotalAt(int level) => level==G.Level ? G.GoalTotal :
        Crystals.GoalCountAt(level)+(Crystals.ShieldTargetAt(level)>0 ? 1 : 0);

    private StackPanel GoalStrip(int level,bool live)
    {
        var strip=new StackPanel { Spacing=2 };
        int total=GoalTotalAt(level);
        int count=level==G.Level ? G.GoalCount : Crystals.GoalCountAt(level);
        int columns=total>4 ? (total+1)/2 : total;
        var row=new StackPanel();
        for(int i=0;i<total;i++)
        {
            if(i%columns==0)
            {
                row=new StackPanel { Orientation=Orientation.Horizontal,Spacing=columns==4 ? 7 : 14,
                    HorizontalAlignment=HorizontalAlignment.Center };
                strip.Children.Add(row);
            }
            int color=i==count ? 0 : Crystals.GoalColor(level,i);
            int need=color==0 ? (level==G.Level ? G.ShieldTarget : Crystals.ShieldTargetAt(level)) :
                level==G.Level ? G.RequiredColor(i) : Crystals.GoalAmount(level,i);
            int got=color==0 ? G.ShieldsRemoved : G.Collected(color);
            var pair=new StackPanel { Orientation=Orientation.Horizontal,Spacing=4 };
            int size=live ? 26 : 21;
            pair.Children.Add(new TargetIcon(color) { Width=size,Height=size });
            pair.Children.Add(new TextBlock { Text=live ? got>=need ? "✓" : $"{got}/{need}" : $"×{need}",
                Foreground=live && got>=need ? Brushes.Aquamarine : Brushes.White,FontWeight=FontWeight.Bold });
            row.Children.Add(pair);
        }
        return strip;
    }

    private Control LevelRow(int n)
    {
        bool header=n==0, current=n==G.Level;
        var grid=new Grid { ColumnDefinitions=new ColumnDefinitions("*,*,*,*") };
        void Cell(int column,string text,IBrush color)
        {
            var label=new TextBlock { Text=text,FontWeight=FontWeight.Bold,FontSize=header ? 12 : 15,
                Foreground=color, HorizontalAlignment=HorizontalAlignment.Center };
            Grid.SetColumn(label,column);
            grid.Children.Add(label);
        }
        Cell(0,header ? "Уровень" : (current ? "▶ " : n<G.Level ? "✓ " : "")+n,Brushes.Gold);
        Cell(1,header ? "Собрать" : Crystals.TargetAt(n).ToString(),Brushes.White);
        Cell(2,header ? "Алмазы" : $"+{Crystals.RewardAt(n)} ◆",Brushes.Aquamarine);
        Cell(3,header ? "Переход" : n<Crystals.LastLevel ? "+5 ϟ" : "—",Brushes.Wheat);
        var content=new StackPanel { Spacing=3,VerticalAlignment=VerticalAlignment.Center };
        content.Children.Add(grid);
        bool extra=GoalTotalAt(n)>0;
        if(extra) content.Children.Add(GoalStrip(n,false));
        return new Border { Child=content,Height=header ? 22 : GoalTotalAt(n)>4 ? 86 : extra ? 62 : 42,CornerRadius=new(11),
            Background=header ? null : Brush.Parse(current ? "#176B70" : n<G.Level ? "#303357" : "#493C73"),
            BorderThickness=new(current ? 1 : 0),BorderBrush=Brushes.Aquamarine };
    }

    private void Help(object? sender,RoutedEventArgs e)
    {
        if(Board.Busy) return;
        Show("Как играть");
        Body.Children.Add(new Viewbox { StretchDirection=StretchDirection.DownOnly,Child=new CrystalGuide() });
    }
}
