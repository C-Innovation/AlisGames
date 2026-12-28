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

public partial class TriplesPage : BasePage
{
    private readonly Workshop save;
    private readonly string path;
    private Triples G => save.Triples;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private TopLevel? host;
    private bool failed, resetting;
    private Action? accept;
    private int dailyBonus;
    public TriplesPage() : this(MagicPage.SavePath) { }
    public TriplesPage(string file)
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
        Board.Pick+=Pick;
        Board.Finished+=()=>{
            Update();
            if(G.Won)
            {
                Sound("tripleWin");
                Victory();
                Confetti.ShowReward($"+{G.Reward} ◆"+(dailyBonus>0 ? $"   +{dailyBonus} ◈" : ""));
            }
            else if(dailyBonus>0)
            {
                Confetti.ShowReward($"Задание дня  +{dailyBonus} ◈");
            }
            dailyBonus=0;
        };
        timer.Tick+=(_,_)=>{
            if (G.Recover()) { Update(); if(!G.Active && G.Attempts==1) Board.ResetHint(); }
            else UpdateAttempts();
        };
        AttachedToVisualTree+=(_,_)=>{
            host=TopLevel.GetTopLevel(this);
            if (host!=null) host.BackRequested+=Back;
            G.Recover();
            Update();
            timer.Start();
            if(!G.Changed && !G.Won) { Commit(); Spin(); }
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
        Board.ResetHint();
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
        Board.ResetHint(false);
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
        ParentPanel.Content=new ParentForm(save,ApplicationPage.Triples,result =>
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
        Stats.Text=$"Карт {G.Remaining}  ·  +{G.Reward} ◆"+(G.Attempts<AttemptGame.MaxAttempts ? $"  ·  ♥ {seconds/60:00}:{seconds%60:00}" : "");
    }

    private void Update()
    {
        UpdateAttempts();
        Title.Text=$"Уровень {G.Level} / 200 ▾";
        Balance.Text=$"◆ {G.Gems}";
        Stars.Content=$"◈ {save.Profile.Stars}";
        Audio.Symbol=G.Sound ? "Выключить звук" : "Включить звук";
        Store.IsEnabled=G.Row.Length>=3;
        Undo.IsEnabled=G.CanUndo;
        Shuffle.IsEnabled=G.CanShuffle;
        Hint.Text=failed ? "Сохранение недоступно." :
            G.Full ? "Ряд заполнен. Отложите три карты, отмените ход или начните заново." :
            !G.Active ? "Нажимайте на светлые карты. Три одинаковые исчезнут из ряда." :
            G.Row.Length==6 ? "Осталось одно место! Завершите тройку." :
            $"Собрано троек  {(G.Count-G.Remaining)/3} из {G.Count/3}";
    }

    private void Pick(int i)
    {
        if(failed || Shade.IsVisible || G.Full) return;
        Board.CaptureCards();
        int stars=save.Profile.Stars;
        if(!G.Pick(i)) { if(G.Attempts==0) BuyLife(null,null); return; }
        dailyBonus=save.Profile.Stars-stars;
        Commit();
        Sound(G.Match.Length==3 ? "triple" : "tile");
        Board.Animate(picked:i);
    }

    private void Spin()
    {
        Board.CaptureCards();
        Sound("shuffle");
        Board.Animate(true);
    }

    private void Victory()
    {
        bool last=G.Level==Triples.LastLevel;
        Ask(last ? "Пройдены все 200 уровней!" : $"Уровень {G.Level} пройден!",
            $"Собрано троек  {G.Count/3}    ·    Награда  ◆ {G.Reward}\nБаланс  ◆ {G.Gems}",
            last ? "Главное меню" : "Следующий уровень  ›",()=>
            {
                if(last) IoC.Application.GoToPage(ApplicationPage.Main);
                else if(G.Next()) { Commit(); Spin(); }
            },cancel:false);
        NewAfterWin.IsVisible=last;
    }

    private void Purchase(string title,string info,int cost,Func<bool> action,bool spin=false,bool animate=true)
    {
        bool enough=G.Gems>=cost;
        Ask(title,info+$"\n\nБаланс  ◆ {G.Gems}"+(enough ? "" : "\nНедостаточно алмазов"),
            $"Подтвердить   ◆ {cost}",()=>
            {
                Board.CaptureCards();
                if(action())
                {
                    Commit();
                    Sound(spin ? "shuffle" : animate ? "tile" : "merge");
                    if(animate) Board.Animate(spin);
                }
                else Update();
            },enough && !failed);
    }

    private void NewGame(object? sender,RoutedEventArgs e)
    {
        if (Board.Busy) return;
        resetting=true;
        Ask("Начать «Волшебные тройки» с уровня 1?",
            "Раскладка и текущий прогресс будут потеряны. Вы получите 250 обычных алмазов и 10 попыток. Особые алмазы и другие игры сохранятся. Отменить сброс нельзя.",
            "Сбросить и начать игру",()=>
            {
                G.NewGame();
                Commit(); Spin();
            },!failed);
    }

    private void Replay(object? sender,RoutedEventArgs e)
    {
        if(!G.Changed) { Hint.Text="Уровень уже в начальном состоянии."; return; }
        G.Recover();
        if(G.Attempts==0) { BuyLife(null,null); return; }
        Ask("Переиграть уровень?","Вернётся исходная раскладка. Потраченные алмазы не возвращаются. Первый ход спишет одну попытку.",
            "Начать заново",()=>{ if(G.Restart()) { Commit(); Spin(); } });
    }
    private void BuyLife(object? sender,RoutedEventArgs? e)
    {
        if(G.Attempts>=AttemptGame.MaxAttempts) { Hint.Text="Все 10 попыток доступны. Восстановление — одна в час."; return; }
        Purchase("Добавить попытку?","Одна попытка восстанавливается каждый час. Максимум — 10.",Triples.AttemptCost,G.BuyAttempt,animate:false);
    }
    private void Trade(object? sender,RoutedEventArgs e)
    {
        Ask("Обмен особого алмаза",$"Общий баланс  ◈ {save.Profile.Stars}\nОдин особый алмаз добавит 100 обычных в «Волшебных тройках».",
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
        for(int n=1;n<=Triples.LastLevel;n++)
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
            Cell(1,(current ? G.Count : Triples.SizeAt(n)).ToString(),Brushes.White);
            Cell(2,$"+{Triples.RewardAt(n)} ◆",Brushes.Aquamarine);
            LevelList.Children.Add(new Border { Child=grid,Height=42,CornerRadius=new(11),
                Background=Brush.Parse(current ? "#176B70" : done ? "#303357" : "#493C73"),
                BorderBrush=Brushes.Aquamarine,BorderThickness=new(current ? 1 : 0) });
        }
        Dispatcher.UIThread.Post(()=>{
            if(LevelPanel.IsVisible) LevelScroll.Offset=new Vector(0,LevelList.Children[Math.Max(0,G.Level-2)].Bounds.Y);
        },DispatcherPriority.Loaded);
    }

    private void Help(object? sender,RoutedEventArgs e) =>
        Ask("Волшебные тройки","Выбирайте карты, которые ничем не накрыты. Внизу семь мест. Три одинаковые карты исчезнут, даже если третья заняла последнее место.\n\nОтложенные карты лежат в трёх стопках. Нажмите на верхнюю, чтобы вернуть её в ряд. Перемешивание затрагивает только основную фигуру.\n\nЧерез 10 секунд золотой рамкой выделится тройка. Если её нет, бирюзовая рамка покажет карту, которая откроет путь к тройке. Первый ход стоит одну попытку.","Понятно",()=>{});
    private void PutAside(object? sender,RoutedEventArgs e) =>
        Purchase("Отложить три карты?","Три карты слева лягут над рядом поверх ранее отложенных карт.",Triples.StorePrice,G.Store);
    private void TakeBack(object? sender,RoutedEventArgs e) =>
        Purchase("Отменить ход?","Последняя карта вернётся на прежнее место.",Triples.UndoPrice,G.Undo);
    private void Mix(object? sender,RoutedEventArgs e) =>
        Purchase("Перемешать карты?","Карты в ряду и в трёх стопках останутся на своих местах.",Triples.ShufflePrice,G.Shuffle,true);
    private void ToggleSound(object? sender,RoutedEventArgs e) { G.Sound=!G.Sound; Commit(); Sound("merge"); }
}
