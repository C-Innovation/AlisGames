using System;
using System.IO;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AlisGames.Core;

namespace AlisGames;

public partial class HoneyPage : BasePage
{
    private readonly Workshop save;
    private readonly string path;
    private Honeycomb G => save.Honey;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private TopLevel? host;
    private bool failed, resetting;
    private Action? accept;

    public HoneyPage() : this(MagicPage.SavePath) { }
    public HoneyPage(string file)
    {
        InitializeComponent();
        DialogBackdrop.Bind(Shade,Cancel,()=>Close(null,new RoutedEventArgs()));
        GameLayout.Adapt(this,Surface);
        path=file;
        try { save=Workshop.Load(file); }
        catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            save=new Workshop();
            failed=true;
        }
        Board.Game=G;
        Board.Reset();
        Board.Pick+=Pick;
        Board.Drop+=Drop;
        Surface.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent,(_,e)=>{
            if(Shade.IsVisible || Board.Busy) return;
            var p=e.GetPosition(Board);
            if(p.X<0 || p.Y<0 || p.X>=Board.Bounds.Width || p.Y>=Board.Bounds.Height)
            {
                if(Board.Tool!=HoneyTool.None || Board.Selection>=0) { Board.Select(HoneyTool.None); Update(); }
            }
        },RoutingStrategies.Tunnel);
        Board.Finished+=()=>{
            Update();
            if(G.Won)
            {
                Sound("tripleWin");
                Victory();
                Confetti.ShowReward($"+{G.Reward} ◆");
            }
        };
        timer.Tick+=(_,_)=>{ if(G.Recover()) Update(); else UpdateAttempts(); };
        AttachedToVisualTree+=(_,_)=>{
            host=TopLevel.GetTopLevel(this);
            if (host!=null) host.BackRequested+=Back;
            G.Recover();
            Update();
            timer.Start();
            if(!G.Changed && !G.Won) Commit();
        };
        DetachedFromVisualTree+=(_,_)=>{
            timer.Stop();
            if (host!=null) host.BackRequested-=Back;
        };
        Update();
        if (G.Won) Victory();
    }

    private void Back(object? sender,RoutedEventArgs e)
    {
        e.Handled=true;
        if (Shade.IsVisible && Cancel.IsVisible) Close(sender,e);
        else Home(sender,e);
    }
    private void Home(object? sender,RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Main);
    private void Close(object? sender,RoutedEventArgs e)
    {
        LevelPanel.IsVisible=false;
        LevelList.Children.Clear();
        ParentPanel.Content=null;
        ParentPanel.IsVisible=false;
        Description.IsVisible=true;
        Shade.IsVisible=false;
        Surface.IsEnabled=true;
        if(Board.Tool==HoneyTool.Break) Board.Select(HoneyTool.Break);
        Update();
        accept=null;
        if (resetting && G.Won) Victory();
        resetting=false;
    }
    private void Ask(string title,string info,string button,Action action,bool enabled=true,bool cancel=true)
    {
        if (Board.Busy) return;
        DialogScroll.Offset=default;
        Accept.IsVisible=true;
        NewAfterWin.IsVisible=false;
        Heading.Text=title;
        Description.Text=info;
        Accept.Content=button;
        Accept.IsEnabled=enabled;
        Cancel.IsVisible=cancel;
        accept=action;

        Surface.IsEnabled=false;
        Shade.IsVisible=true;
    }
    private void Confirm(object? sender,RoutedEventArgs e)
    {
        resetting=false;
        var action=accept;
        Close(sender,e);
        action?.Invoke();
    }

    private void ParentRefill(object? sender,RoutedEventArgs e)
    {
        if (Board.Busy) return;
        if (failed) { Confetti.ShowNotice("Сохранение недоступно"); return; }
        Ask(save.HasPassword ? "Пополнение запаса" : "Задайте родительский пароль","","",()=>{});
        Accept.IsVisible=Description.IsVisible=false;
        ParentPanel.IsVisible=true;
        ParentPanel.Content=new ParentForm(save,ApplicationPage.Honey,result =>
        {
            Close(sender,e);
            if (result==null) { Confetti.ShowNotice("Неверный пароль"); return; }
            Commit();
            if (failed) return;
            if (result.Length==0) ParentRefill(sender,e);
            else Confetti.ShowNotice(result);
        });
    }

    private void Commit()
    {
        if (!failed)
        {
            try { save.Save(path); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { failed=true; }
        }
        Update();
    }
    private void Sound(string key)
    {
        if(G.Sound) GameAudio.Play?.Invoke(key);
    }

    private void UpdateAttempts()
    {
        Lives.Content=$"♥ {G.Attempts}/{AttemptGame.MaxAttempts}  +";
        int seconds=G.NextAttempt;
        Stats.Text=$"Цель {G.Target}  ·  +{G.Reward} ◆"+(G.Attempts<AttemptGame.MaxAttempts ? $"  ·  ♥ {seconds/60:00}:{seconds%60:00}" : "");
    }

    private void Update()
    {
        UpdateAttempts();
        Title.Text=$"Уровень {G.Level} / 200 ▾";
        Balance.Text=$"◆ {G.Gems}";
        Stars.Content=$"◈ {save.Profile.Stars}";
        Audio.Symbol=G.Sound ? "Выключить звук" : "Включить звук";
        Store.IsEnabled=Undo.IsEnabled=Shuffle.IsEnabled=!Board.Busy && !G.Won && !failed;
        Store.Background=Brush.Parse(Board.Tool==HoneyTool.Break ? "#BB682A" : "#504881");
        Undo.Background=Brush.Parse(Board.Tool==HoneyTool.Move ? "#BB682A" : "#8E4066");
        Hint.Text=failed ? "Сохранение недоступно." : G.Won ? "Нажмите на номер уровня, чтобы продолжить." :
            Board.Tool==HoneyTool.Break ? "Нажмите на стопку для разбора. Пустая ячейка отменит выбор." :
            Board.Tool==HoneyTool.Move ? "Перетащите стопку на свободную ячейку." :
            G.Full ? "Нет места. Разберите стопку или переиграйте уровень." :
            "Соберите 10 фишек одного цвета. Потяните поле, чтобы сдвинуть его.";
    }

    private void Play()
    {
        Board.Animate();
        Commit();
    }

    private void Pick(int i)
    {
        if(failed || Board.Busy || Shade.IsVisible || G.Won) return;
        if(!G.Occupied(i)) { Board.Select(HoneyTool.None); Update(); return; }
        if(Board.Tool==HoneyTool.Break)
        {
            Board.Select(HoneyTool.Break,i);
            Ask("Разобрать стопку?", "Освободить выбранную ячейку за 100 ◆?", "Разобрать за 100 ◆",
                ()=>{ if(G.Break(i)) Play(); });
        }
        else if(Board.Tool==HoneyTool.Move) Board.Select(HoneyTool.Move,i);
    }

    private void Drop(int from,int to)
    {
        if(failed || Board.Busy || Shade.IsVisible || G.Won) return;
        if(from>=G.Count)
        {
            if(G.Place(from-G.Count,to)) Play();
            else if(G.Free(to) && G.Attempts==0) BuyLife(null,null);
            else { Board.Select(HoneyTool.None); Confetti.ShowNotice("Выберите свободную ячейку"); }
        }
        else if(Board.Tool==HoneyTool.Move)
        {
            if(G.Move(from,to)) Play();
            else { Board.Select(HoneyTool.None); Update(); }
        }
    }

    private void Spin() { Board.Reset(); Update(); }
    private void Left(object? sender,RoutedEventArgs e)=>Board.Rotate(-1);
    private void Right(object? sender,RoutedEventArgs e)=>Board.Rotate(1);

    private void Victory()
    {
        bool last=G.Level==Honeycomb.LastLevel;
        Ask(last ? "Пройдены все 200 уровней!" : $"Уровень {G.Level} пройден!",
            $"Счёт  {G.Score}    ·    Награда  ◆ {G.Reward}\nБаланс  ◆ {G.Gems}",
            last ? "Главное меню" : "Следующий уровень  ›",()=>
            {
                if(last) IoC.Application.GoToPage(ApplicationPage.Main);
                else if(G.Next()) { Commit(); Spin(); }
            },cancel:false);
        NewAfterWin.IsVisible=last;
    }

    private void Purchase(string title,string info,int cost,Func<bool> action)
    {
        bool enough=G.Gems>=cost;
        Ask(title,info+$"\n\nБаланс  ◆ {G.Gems}"+(enough ? "" : "\nНедостаточно алмазов"),
           $"Подтвердить   ◆ {cost}",()=>{
               if(action()) { Commit(); Sound("merge"); }
           },enough && !failed);
    }

    private void NewGame(object? sender,RoutedEventArgs e)
    {
        if (Board.Busy) return;
        resetting=true;
        Ask("Начать «Самоцветные соты» с уровня 1?",
            "Раскладка и текущий прогресс будут потеряны. Вы получите 250 обычных алмазов и 10 попыток. Особые алмазы и другие игры сохранятся. Отменить сброс нельзя.",
            "Сбросить и начать игру",()=>
            {
                G.NewGame();
                Commit(); Spin();
            },!failed);
    }

    private void Replay(object? sender,RoutedEventArgs e)
    {
        if(G.Won) { Victory(); return; }
        if(!G.Changed) { Hint.Text="Уровень уже в начальном состоянии."; return; }
        G.Recover();
        if(G.Attempts==0) { BuyLife(null,null); return; }
        Ask("Переиграть уровень?","Вернётся исходная раскладка. Потраченные алмазы не возвращаются. Первый ход спишет одну попытку.",
            "Начать заново",()=>{ if(G.Restart()) { Commit(); Spin(); } });
    }
    private void BuyLife(object? sender,RoutedEventArgs? e)
    {
        if(G.Attempts>=AttemptGame.MaxAttempts) { Hint.Text="Все 10 попыток доступны. Восстановление — одна в час."; return; }
        Purchase("Добавить попытку?","Одна попытка восстанавливается каждый час. Максимум — 10.",Honeycomb.AttemptCost,G.BuyAttempt);
    }
    private void Trade(object? sender,RoutedEventArgs e)
    {
        Ask("Обмен особого алмаза",$"Общий баланс  ◈ {save.Profile.Stars}\nОдин особый алмаз добавит 100 обычных в «Самоцветных сотах».",
            "1 ◈   →   100 ◆",()=>{ if(G.Exchange()) Commit(); },save.Profile.Stars>0 && !failed);
    }
    private void ShowLevels(object? sender,RoutedEventArgs e)
    {
        if(G.Won && !Shade.IsVisible) { Victory(); return; }
        if(Board.Busy) return;
        Ask("Награды уровней","","",()=>{});
        Accept.IsVisible=Description.IsVisible=false;
        LevelPanel.Height=Math.Clamp(Bounds.Height-165,140,540);
        LevelPanel.IsVisible=true;
        for(int n=1;n<=Honeycomb.LastLevel;n++)
        {
            bool current=n==G.Level, done=n<G.Level || current && G.Won;
            var grid=new Grid { ColumnDefinitions=new ColumnDefinitions("*,*,*") };
            void Cell(int column,string text,IBrush color)
            {
                var label=new TextBlock { Text=text,Foreground=color,FontSize=16,FontWeight=FontWeight.Bold,
                    HorizontalAlignment=HorizontalAlignment.Center };
                Grid.SetColumn(label,column);
                grid.Children.Add(label);
            }
            Cell(0,(done ? "✓ " : current ? "▶ " : "")+n,Brushes.Gold);
            Cell(1,(current ? G.Target : Honeycomb.TargetAt(n)).ToString(),Brushes.White);
            Cell(2,$"+{Honeycomb.RewardAt(n)} ◆",Brushes.Aquamarine);
            LevelList.Children.Add(new Border { Child=grid,Height=42,CornerRadius=new(11),
                Background=Brush.Parse(current ? "#176B70" : done ? "#303357" : "#493C73"),
                BorderBrush=Brushes.Aquamarine,BorderThickness=new(current ? 1 : 0) });
        }
        Dispatcher.UIThread.Post(()=>{
            if(LevelPanel.IsVisible) LevelScroll.Offset=new Vector(0,LevelList.Children[Math.Max(0,G.Level-2)].Bounds.Y);
        },DispatcherPriority.Loaded);
    }

    private void Help(object? sender,RoutedEventArgs e) =>
        Ask("Самоцветные соты","Перетащите стопку снизу на пустую соту или нажмите сначала на стопку, затем на соту. Новые стопки появятся, когда вы расставите все три.\n\nОдинаковые верхние фишки в соседних сотах собираются вместе. От 10 фишек одного цвета исчезают и приносят по очку за каждую. Две собранные за ход стопки удваивают очки, три — утраивают и так далее. Замки открываются за очки.\n\nДвигайте поле пальцем или мышью, поворачивайте стрелками. Первый ход стоит одну попытку.","Понятно",()=>{});
    private void Arm(HoneyTool tool,int cost)
    {
        if(Board.Busy || failed || G.Won) return;
        if(G.Gems<cost) { Confetti.ShowNotice("Не хватает алмазов"); return; }
        Board.Select(tool);
        Update();
    }
    private void PutAside(object? sender,RoutedEventArgs e)=>Arm(HoneyTool.Break,Honeycomb.BreakCost);
    private void TakeBack(object? sender,RoutedEventArgs e)=>Arm(HoneyTool.Move,Honeycomb.MoveCost);
    private void Mix(object? sender,RoutedEventArgs e)
    {
        if(Board.Busy || failed || G.Won) return;
        Ask("Обновить стопки?", "Внизу появятся три новые стопки.", "Обновить за 50 ◆",
            ()=>{ if(G.Refresh()) Play(); },G.Gems>=Honeycomb.RefreshCost);
        if(G.Gems<Honeycomb.RefreshCost) Description.Text="Не хватает алмазов.";
    }
    private void ToggleSound(object? sender,RoutedEventArgs e) { G.Sound=!G.Sound; Commit(); Sound("merge"); }
}
