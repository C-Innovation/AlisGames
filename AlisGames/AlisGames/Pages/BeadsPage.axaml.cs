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

public partial class BeadsPage : BasePage
{
    private readonly Workshop save;
    private readonly string path;
    private Beads G => save.Beads;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private TopLevel? host;
    private bool failed, resetting;
    private Action? accept;

    public BeadsPage() : this(MagicPage.SavePath) { }
    public BeadsPage(string file)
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
        Board.Finished+=Update;
        timer.Tick+=(_,_)=>{
            if (G.Recover()) Update();
            else UpdateAttempts();
        };
        AttachedToVisualTree+=(_,_)=>{
            host=TopLevel.GetTopLevel(this);
            if (host!=null) host.BackRequested+=Back;
            G.Recover();
            Update();
            timer.Start();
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
        ParentPanel.Content=new ParentForm(save,ApplicationPage.Beads,result =>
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
        Stats.Text=$"Бусин {G.Strand.Count}/{G.Count}  ·  +{G.Reward} ◆"+(G.Attempts<AttemptGame.MaxAttempts ? $"  ·  ♥ {seconds/60:00}:{seconds%60:00}" : "");
    }

    private void Update()
    {
        UpdateAttempts();
        Title.Text=$"Уровень {G.Level} / 200 ▾";
        Balance.Text=$"◆ {G.Gems}";
        Stars.Content=$"◈ {save.Profile.Stars}";
        Audio.Symbol=G.Sound ? "Выключить звук" : "Включить звук";
        Done.IsEnabled=!failed && !Board.Busy && G.Active && G.Strand.Count==G.Count;
        Hint.Text=failed ? "Сохранение недоступно." :
            G.Strand.Count==G.Count ? "Проверьте узор и нажмите галочку." :
            G.Threads>1 ? $"Нить {G.Strand.Count/G.Length+1} из {G.Threads} · слева направо" :
            !G.Active ? "Собирайте слева направо. Старт — 1 попытка." :
            "Нажмите на последнюю бусину, чтобы снять её.";
        Board.InvalidateVisual();
    }

    private void Pick(int index)
    {
        if(failed || Shade.IsVisible || Board.Busy) return;
        bool undo=index<0;
        if(undo)
        {
            int id=G.Strand[^1];
            index=0;
            while(G.Boxes[index]!=id) index++;
            if(!G.Undo()) return;
        }
        else if(!G.Pick(index))
        {
            if(!G.Active && G.Attempts==0) BuyLife(null,null);
            return;
        }
        Board.Animate(index,undo);
        Sound(undo ? "beadOff" : "beadOn");
        Commit();
    }
    private void Submit(object? sender,RoutedEventArgs e)
    {
        if(!Done.IsEnabled || Board.Busy) return;
        int before=save.Profile.Stars;
        bool success=G.Submit();
        Commit();
        if(success)
        {
            Sound("beadWin");
            Victory();
            int bonus=save.Profile.Stars-before;
            Confetti.ShowReward($"+{G.Reward} ◆"+(bonus>0 ? $"   +{bonus} ◈" : ""));
        }
        else
        {
            Sound("retry");
            Ask("Узор отличается", $"Попробуйте ещё раз с тем же образцом. Потрачена одна попытка. Осталось ♥ {G.Attempts}.",
                "Попробовать снова",()=>{ if(G.Attempts==0) BuyLife(null,null); },cancel:false);
        }
    }

    private void Victory()
    {
        bool last=G.Level==Beads.LastLevel;
        Ask(last ? "Пройдены все 200 уровней!" : $"Уровень {G.Level} пройден!",
            $"Бусин в ожерелье  {G.Count}    ·    Награда  ◆ {G.Reward}\nБаланс  ◆ {G.Gems}",
            last ? "Главное меню" : "Следующий уровень  ›",()=>
            {
                if(last) IoC.Application.GoToPage(ApplicationPage.Main);
                else if(G.Next()) { Board.ResetScroll(); Commit(); }
            },cancel:false);
        NewAfterWin.IsVisible=last;
    }

    private void NewGame(object? sender,RoutedEventArgs e)
    {
        if (Board.Busy) return;
        resetting=true;
        Ask("Начать «Бусинки самоцветов» с уровня 1?",
            "Ожерелье и текущий прогресс будут потеряны. Вы получите 250 обычных алмазов и 10 попыток. Особые алмазы и другие игры сохранятся. Отменить сброс нельзя.",
            "Сбросить и начать игру",()=>
            {
                G.NewGame();
                Board.ResetScroll();
                Commit();
            },!failed);
    }

    private void Replay(object? sender,RoutedEventArgs e)
    {
        if(Board.Busy || failed) return;
        if(!G.Changed) { Hint.Text="Уровень уже в начальном состоянии."; return; }
        G.Recover();
        if(G.Attempts==0) { BuyLife(null,null); return; }
        Ask("Переиграть уровень?","Нити станут пустыми, образец останется прежним. Первая бусина спишет новую попытку.",
            "Начать заново",()=>{ G.Restart(); Commit(); });
    }
    private void BuyLife(object? sender,RoutedEventArgs? e)
    {
        G.Recover();
        if(G.Attempts>=AttemptGame.MaxAttempts) { Hint.Text="Все 10 попыток доступны. Восстановление — одна в час."; return; }
        Ask("Добавить попытку?", "Одна попытка восстанавливается каждый час. Максимум — 10."+
            (G.Gems<Beads.AttemptCost ? "\nНедостаточно алмазов." : ""),
            $"Купить  ♥ 1   ◆ {Beads.AttemptCost}",()=>{ if(G.BuyAttempt()) Commit(); },G.Gems>=Beads.AttemptCost && !failed);
    }
    private void Trade(object? sender,RoutedEventArgs e)
    {
        Ask("Обмен особого алмаза",$"Общий баланс  ◈ {save.Profile.Stars}\nОдин особый алмаз добавит 100 обычных в игре «Бусинки самоцветов».",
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
        for(int n=1;n<=Beads.LastLevel;n++)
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
            Cell(1,current ? $"{G.Threads} × {G.Length}" : $"{Beads.ThreadsAt(n)} × {Beads.LengthAt(n)}",Brushes.White);
            Cell(2,$"+{Beads.RewardAt(n)} ◆",Brushes.Aquamarine);
            LevelList.Children.Add(new Border { Child=grid,Height=42,CornerRadius=new(11),
                Background=Brush.Parse(current ? "#176B70" : done ? "#303357" : "#493C73"),
                BorderBrush=Brushes.Aquamarine,BorderThickness=new(current ? 1 : 0) });
        }
        Dispatcher.UIThread.Post(()=>{
            if(LevelPanel.IsVisible) LevelScroll.Offset=new Vector(0,LevelList.Children[Math.Max(0,G.Level-2)].Bounds.Y);
        },DispatcherPriority.Loaded);
    }

    private void Help(object? sender,RoutedEventArgs e) =>
        Ask("Бусинки самоцветов","Соберите ожерелье слева направо, как на образце. Заполняйте нити сверху вниз. Подсвечена текущая нить. Листайте шкатулки вбок свайпом, стрелками или колёсиком. Нажмите на шкатулку, чтобы выбрать бусину. Число показывает остаток. Нажмите последнюю бусину на своей нити, чтобы вернуть её.\n\nКогда все нити заполнятся, нажмите галочку. Если узор отличается, придётся начать заново. Первая бусина каждой игры стоит одну попытку.","Понятно",()=>{});
    private void ToggleSound(object? sender,RoutedEventArgs e) { G.Sound=!G.Sound; Commit(); Sound("glass"); }
}
