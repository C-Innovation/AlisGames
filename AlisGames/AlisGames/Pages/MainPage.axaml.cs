using System;
using System.IO;
using AlisGames.Core;
using AlisGames.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace AlisGames;

public partial class MainPage : BasePage<MainPageViewModel>
{
    private readonly GameProfile? profile;
    private TopLevel? host;
    private readonly DispatcherTimer timer = new() { Interval=TimeSpan.FromSeconds(1) };
    public MainPage() : this(null) { }
    public MainPage(MainPageViewModel? vm) : base(vm)
    {
        InitializeComponent();
        DialogBackdrop.Bind(Overlay,DismissButton,()=>CloseDaily(null,new RoutedEventArgs()));
        var players=PlayerProfiles.Local;
        PlayerName.Text=players.ReadError ? "Ошибка чтения профилей" : $"Профиль · {players.Active.Name}";
        Cards.IsEnabled=!players.ReadError;
        try
        {
            var save=Workshop.Load(MagicPage.SavePath);
            profile=save.Profile;
            if(save.HasPuzzle && save.Puzzle.Active) PlayPuzzle.Content="Продолжить";
            if(save.HasHoney && (save.Honey.Changed || save.Honey.Level>1))
                PlayHoney.Content=$"Продолжить · {save.Honey.Level}";
            if(save.Beads.Level>1 || save.Beads.Active) PlayBeads.Content=$"Продолжить · {save.Beads.Level}";
            if(save.Triples.Level>1 || save.Triples.Changed)
                PlayTriples.Content=$"Продолжить · {save.Triples.Level}";
            if(save.Crystals.Level>1 || save.Crystals.Progress>0)
                PlayCrystals.Content=$"Продолжить · {save.Crystals.Level}";
            if (save.Flasks.Level>1 || save.Flasks.Active)
                PlayFlasks.Content=$"Продолжить · {save.Flasks.Level}";
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Wallet.Text="Счёт недоступен";
        }
        if (profile!=null)
        {
            if (profile.WorkshopStarted) Play.Content="Продолжить";
            Currency.Set(Wallet,$"◈ {profile.Stars}");
        }
        SizeChanged += (_,e) =>
        {
            double width=e.NewSize.Width, height=e.NewSize.Height;
            int columns=width>=1400 ? 4 : width>=745 ? 3 : width>=460 ? 2 : 1;
            int rows=(Cards.Children.Count+columns-1)/columns;
            double tile=columns==1 ? Math.Min(width-24, Math.Max(235,(height-196)*.445)) :
                Math.Min((width-32-12*(columns-1))/columns, Math.Max(215,(height-170)/rows));
            Cards.ColumnDefinitions=new ColumnDefinitions();
            Cards.RowDefinitions=new RowDefinitions();
            for(int i=0;i<columns*2;i++) Cards.ColumnDefinitions.Add(new ColumnDefinition((Math.Clamp(tile,80,390)-12)/2,GridUnitType.Pixel));
            for(int i=0;i<rows;i++) Cards.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for(int i=0;i<Cards.Children.Count;i++)
            {
                var card=Cards.Children[i];
                int row=i/columns;
                int count=Math.Min(columns,Cards.Children.Count-row*columns);
                Grid.SetColumn(card,columns-count+2*(i%columns));
                Grid.SetColumnSpan(card,2);
                Grid.SetRow(card,row);
            }
        };
        timer.Tick+=(_,_)=> { if (profile?.Refresh()==true) FillGoals(); };
        AttachedToVisualTree+=(_,_) =>
        {
            host=TopLevel.GetTopLevel(this);
            if (host!=null) host.BackRequested+=Back;
        };
        DetachedFromVisualTree+=(_,_) =>
        {
            timer.Stop();
            if (host!=null) host.BackRequested-=Back;
        };
    }

    private void Back(object? sender,RoutedEventArgs e)
    {
        if (!Overlay.IsVisible) return;
        e.Handled=true;
        CloseDaily(sender,e);
    }
    private void CloseDaily(object? sender,RoutedEventArgs e)
    {
        timer.Stop();
        Overlay.IsVisible=false;
        Menu.IsEnabled=true;
    }
    private void Daily(object? sender,RoutedEventArgs e)
    {
        FillGoals();
        Menu.IsEnabled=false;
        Overlay.IsVisible=true;
        timer.Start();
    }
    private void FillGoals()
    {
        Goals.Children.Clear();
        static TextBlock Label(string text,string color="#EEE7FF",int size=14) =>
            new() { Text=text, TextWrapping=TextWrapping.Wrap, Foreground=Brush.Parse(color), FontSize=size };
        if (profile==null) { Goals.Children.Add(Label("Не удалось прочитать сохранение.")); return; }
        Goals.Children.Add(Label($"Баланс  ◈ {profile.Stars}     Сегодня  {profile.Earned}/35", "#FFC3F6",16));
        foreach (var goal in Enum.GetValues<DailyGoal>())
        {
            if (goal==DailyGoal.Merge || goal==DailyGoal.Pairs)
                Goals.Children.Add(Label(goal==DailyGoal.Merge ? "Волшебная мастерская" : "Найди пару","#FFDD90",17));
            if (goal==DailyGoal.PuzzleJoin) Goals.Children.Add(Label("Пазлы","#FFDD90",17));
            if (goal==DailyGoal.Honey) Goals.Children.Add(Label("Самоцветные соты","#FFDD90",17));
            if (goal==DailyGoal.Beads) Goals.Children.Add(Label("Бусинки самоцветов","#FFDD90",17));
            if (goal==DailyGoal.Triples) Goals.Children.Add(Label("Волшебные тройки","#FFDD90",17));
            if (goal==DailyGoal.Crystals) Goals.Children.Add(Label("3 в ряд: Кристаллы","#FFDD90",17));
            if (goal==DailyGoal.Victory) Goals.Children.Add(Label("Найди пару или Колбы","#FFDD90",17));
            int done=profile.Progress(goal), max=profile.Target(goal);
            var box=new StackPanel {Spacing=6};
            box.Children.Add(Label(goal switch
            {
                DailyGoal.Triples => "Соберите тройки одинаковых карт",
                DailyGoal.Beads => "Соберите бусины в готовых ожерельях",
                DailyGoal.PuzzleJoin => "Соединяйте детали пазла",
                DailyGoal.PuzzleWin => "Соберите картину",
                DailyGoal.Honey => "Соберите фишки в сотах",
                DailyGoal.HoneyLevel or DailyGoal.BeadLevel or DailyGoal.TripleLevel => "Пройдите уровень",
                DailyGoal.Merge => "Объединяйте предметы",
                DailyGoal.Orders => "Выполняйте заказы",
                DailyGoal.Pairs => "Находите одинаковые карты",
                DailyGoal.Crystals => "Соберите кристаллы",
                DailyGoal.Powers => "Активируйте особые кристаллы",
                _ => "Победите на средней или высокой сложности в «Найди пару» или пройдите уровень «Колб» со знаком ?"
            }));
            var status=new Grid { ColumnDefinitions=new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing=9 };
            status.Children.Add(Label($"{done}/{max}"));
            var bar=new ProgressBar { Maximum=max, Value=done, Height=7, VerticalAlignment=VerticalAlignment.Center,
                Foreground=Brush.Parse("#70E4CB"), Background=Brush.Parse("#2D244A") };
            Grid.SetColumn(bar,1);
            status.Children.Add(bar);
            var prize=Label((done==max ? "✓ " : "+")+GameProfile.Prize(goal)+" ◈","#FFC3F6");
            Grid.SetColumn(prize,2);
            status.Children.Add(prize);
            box.Children.Add(status);
            Goals.Children.Add(new Border { Child=box, Background=Brush.Parse("#504175"), Padding=new Thickness(12), CornerRadius=new CornerRadius(14) });
        }
        Goals.Children.Add(Label("Особые алмазы начисляются автоматически. Задания обновляются в полночь. Для обмена нажмите ◈ в мастерской, «Колбах», «Кристаллах» или «Волшебных тройках».", "#DBCFF2",13));
    }

    private void OpenTriples(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Triples);
    private void OpenPuzzle(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Puzzle);
    private void OpenHoney(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Honey);
    private void OpenBeads(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Beads);
    private void OpenCrystals(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Crystals);
    private void OpenFlasks(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Flasks);
    private void OpenPairs(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Pairs);
    private void OpenGame(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Magic);
}
