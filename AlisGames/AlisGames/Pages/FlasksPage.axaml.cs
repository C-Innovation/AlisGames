using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AlisGames.Core;

namespace AlisGames;

public partial class FlasksPage : BasePage
{
    private readonly Workshop save;
    private readonly string path;
    private Flasks G => save.Flasks;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private TopLevel? host;
    private bool failed, resetting;
    private int bonus;
    private Action? accept;
    public FlasksPage() : this(MagicPage.SavePath) { }
    public FlasksPage(string file)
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
        Board.FlowStarted+=units=>Sound($"pour{units}");
        Board.GlassFilled+=()=>Sound("glass");
        Board.PourCompleted+=()=>
        {
            Update();
            if (G.Won)
            {
                Sound("flaskWin");
                Victory(bonus);
                Confetti.ShowReward(G.IsReplay ? $"Ходы  {G.Moves}" : $"+{G.Reward} ◆");
            }
        };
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
        ParentPanel.Content=null;
        ParentPanel.IsVisible=false;
        Description.IsVisible=true;
        Shade.IsVisible=false;
        Surface.IsEnabled=true;
        accept=null;
        if (resetting && G.Won) Victory(bonus);
        resetting=false;
    }
    private void Ask(string title,string info,string button,Action action,bool enabled=true,bool cancel=true)
    {
        if (Board.IsPouring) return;
        DialogScroll.Offset=default;
        LevelList.IsVisible=VictoryLevels.IsVisible=false;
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
        if (Board.IsPouring) return;
        if (failed) { Confetti.ShowNotice("Сохранение недоступно"); return; }
        Ask(save.HasPassword ? "Пополнение колб" : "Задайте родительский пароль","","",()=>{});
        Accept.IsVisible=Description.IsVisible=false;
        ParentPanel.IsVisible=true;
        ParentPanel.Content=new ParentForm(save,ApplicationPage.Flasks,result =>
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
        string result=G.IsReplay ? $"Рекорд  {(G.Best(G.Level)>0 ? G.Best(G.Level).ToString() : "—")}" : $"+{G.Reward} ◆";
        Currency.Set(Stats,$"Ходы {G.Moves}   ·   {result}"+(G.Attempts<AttemptGame.MaxAttempts ? $"   ·   ♥ {seconds/60:00}:{seconds%60:00}" : ""));
    }
    private void Update()
    {
        UpdateAttempts();
        Title.Text=$"{(G.IsReplay?"Повтор":"Колбы")}  {G.Level} / 200 ▾";
        Currency.Set(Balance,$"◆ {G.Gems}");
        Stars.Content=$"◈ {save.Profile.Stars}";
        Audio.Symbol=G.Sound ? "Выключить звук" : "Включить звук";
        Numbers.Opacity=Board.Labels ? 1 : .75;
        Reveal.IsEnabled=G.Unknown>0;
        Extra.IsEnabled=G.ExtraCount<byte.MaxValue;
        Currency.Set(ExtraPrice,$"+1  ◆ {Flasks.ExtraCost}");
        Undo.IsEnabled=G.CanUndo;
        Hint.Text=failed ? "Сохранение недоступно. Изменения не записываются." :
            G.Won ? "Уровень пройден!" :
            !G.Active && G.Attempts==0 ? "Нет попыток. Для пополнения нажмите ♥." :
            G.Stuck ? "Нет полезных ходов. Попробуйте отмену, пустую колбу или перезапуск." :
            Board.Selected>=0 ? "Выберите пустую колбу или такой же цвет сверху." :
            !G.Active ? "Соберите каждый цвет отдельно. Первый ход стоит одну попытку." :
            G.Unknown>0 ? "Верхний слой открывается после переливания." :
            "Выберите колбу, затем укажите, куда перелить цвет.";
        Board.InvalidateVisual();
    }
    private void Pick(int index)
    {
        if (G.Won || Shade.IsVisible || Board.IsBusy(index)) return;
        if (!G.Active) G.Recover();
        if (!G.Active && G.Attempts==0) { BuyLife(null,null); return; }
        int from=Board.Selected;
        if(from<0 || index==from)
        {
            Board.Selected=from<0 && G.Height(index)>0 && !G.Finished(index) ? index : -1;
            Update();
            return;
        }
        int amount=G.PourSize(from,index);
        if(amount==0)
        {
            Board.Selected=G.Height(index)>0 && !G.Finished(index) ? index : -1;
            Update();
            if (!failed) Hint.Text="Перелить сюда нельзя. Нужны место и совпадающий цвет.";
            return;
        }
        int id=G.Color(from,G.Height(from)-1);
        int stars=save.Profile.Stars;
        if(!G.Pour(from,index)) return;
        Board.Selected=-1;
        bonus=save.Profile.Stars-stars;
        Board.Animate(from,index,id,amount);
        Commit();
    }
    private void SwitchBoard()
    {
        resetting=false;
        Close(null,new RoutedEventArgs());
        Board.Clear();
        bonus=0;
        Commit();
        if(G.Won) Victory();
    }

    private void ChooseLevel(object? sender,RoutedEventArgs e)
    {
        if(G.Won && !Shade.IsVisible) { Victory(); return; }
        if(Board.IsPouring) return;
        resetting=G.Won;
        Ask("Выбор уровня",G.Completed==0 ? "Пройдите первый уровень, чтобы открыть повторы." :
            "Лучший результат — меньше ходов. Повтор стоит одну попытку, без награды. Основная партия сохранится.",
            G.IsReplay ? $"Вернуться к уровню {G.CampaignLevel}" : "Продолжить",()=>
            {
                if(G.ResumeCampaign()) SwitchBoard();
                else if(G.Won) Victory(bonus);
            });
        LevelList.Children.Clear();
        LevelList.IsVisible=true;
        if(G.IsReplay)
        {
            var resume=new Button { Content=$"↩   Основная игра · {G.CampaignLevel}", HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch };
            resume.Click+=(_,_)=>{ if(G.ResumeCampaign()) SwitchBoard(); };
            LevelList.Children.Add(resume);
        }
        for(int n=G.Completed;n>=1;n--)
        {
            int level=n;
            string score=G.Best(level)>0 ? $"{G.Best(level)}" : "—";
            var row=new Grid { ColumnDefinitions=new ColumnDefinitions("*,Auto") };
            row.Children.Add(new TextBlock { Text=$"Уровень {level}", FontWeight=Avalonia.Media.FontWeight.Bold });
            var record=new TextBlock { Text=$"Ходы  {score}   ›", Foreground=Avalonia.Media.Brush.Parse("#9DF5ED") };
            Grid.SetColumn(record,1);
            row.Children.Add(record);
            var button=new Button { Name=$"Level{level}", Content=row, Height=44,
                HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch,
                HorizontalContentAlignment=Avalonia.Layout.HorizontalAlignment.Stretch };
            button.Click+=(_,_)=>{
                if(G.IsReplay && !G.Won && level==G.Level) { Close(sender,e); return; }
                if(G.ReplayLevel(level)) SwitchBoard();
            };
            LevelList.Children.Add(button);
        }
    }

    private void Victory(int special=0)
    {
        if(G.IsReplay)
        {
            Ask($"Уровень {G.Level} пройден!",$"Ходы  {G.Moves}    ·    Рекорд  {G.Best(G.Level)}\nПовтор без награды.",
                $"Вернуться к уровню {G.CampaignLevel}",()=>{ if(G.ResumeCampaign()) SwitchBoard(); },cancel:false);
            VictoryLevels.IsVisible=true;
            return;
        }
        bool last=G.Level==Flasks.LastLevel;
        Ask(last ? "Пройдены все 200 уровней!" : $"Уровень {G.Level} пройден!",
            $"Ходы  {G.Moves}    ·    Награда  ◆ {G.Reward}\nБаланс  ◆ {G.Gems}"+(special>0 ? $"\nЗадание дня  +{special} ◈" : ""),
            last ? "Главное меню" : "Следующий уровень  ›",()=>
            {
                if(last) IoC.Application.GoToPage(ApplicationPage.Main);
                else if(G.Next()) { Board.Clear(); Commit(); }
            },cancel:false);
        VictoryLevels.IsVisible=true;
        NewAfterWin.IsVisible=last;
    }

    private void Purchase(string title,string info,int cost,Func<bool> action)
    {
        bool enough=G.Gems>=cost;
        Ask(title,info+$"\n\nБаланс  ◆ {G.Gems}"+(enough ? "" : "\nНедостаточно алмазов"),
            $"Подтвердить   ◆ {cost}",()=>
            {
                if(action()) { Board.Clear(); Commit(); Sound("glass"); }
                else Update();
            },enough && !failed);
    }

    private void NewGame(object? sender,RoutedEventArgs e)
    {
        if (Board.IsPouring) return;
        resetting=true;
        Ask("Начать «Колбы» с уровня 1?",
            "Рекорды «Колб», текущий прогресс и подсказки будут потеряны. Вы получите 250 ◆ и 10 попыток. Особые алмазы и другие игры сохранятся. Отменить сброс нельзя.",
            "Сбросить и начать игру",()=>
            {
                Board.Clear();
                G.NewGame();
                Commit();
            },!failed);
    }

    private void Replay(object? sender,RoutedEventArgs e)
    {
        if(!G.Active) { Hint.Text="Уровень уже в начальном состоянии."; return; }
        G.Recover();
        if(G.Attempts==0) { BuyLife(null,null); return; }
        Ask("Переиграть уровень?","Все открытые слои и купленные колбы сохранятся. Первый ход спишет одну попытку.",
            "Начать заново",()=>{ if(G.Restart()) { Board.Clear(); Commit(); } });
    }
    private void BuyLife(object? sender,RoutedEventArgs? e)
    {
        if(G.Attempts>=AttemptGame.MaxAttempts) { Hint.Text="Все 10 попыток доступны. Восстановление — одна в час."; return; }
        Purchase("Добавить попытку?","Одна попытка восстанавливается каждый час. Максимум — 10.",Flasks.AttemptCost,G.BuyAttempt);
    }
    private void Trade(object? sender,RoutedEventArgs e)
    {
        Ask("Обмен особого алмаза",$"Общий баланс  ◈ {save.Profile.Stars}\nОдин особый алмаз добавит 100 ◆ в «Колбах».",
            "1 ◈   →   100 ◆",()=>{ if(G.Exchange()) Commit(); },save.Profile.Stars>0 && !failed);
    }
    private void ShowColors(object? sender,RoutedEventArgs e) =>
        Purchase("Показать цвета?",G.Unknown<6 ? $"Откроются все оставшиеся слои ({G.Unknown})." :
            $"Откроется от 5 до {Math.Min(10,G.Unknown)} верхних скрытых слоёв. Они останутся видны при перезапуске.",
            Flasks.ShowCost,()=>G.Reveal()>0);
    private void AddTube(object? sender,RoutedEventArgs e) =>
        Purchase("Добавить пустую колбу?","Вместимость — одна порция. Колба останется до конца уровня, включая перезапуски.",
            Flasks.ExtraCost,G.BuyExtra);
    private void TakeBack(object? sender,RoutedEventArgs e) =>
        Purchase("Забрать последний ход?","Переливание можно отменить, только если оно не заполнило колбу до края.",
            Flasks.UndoCost,G.Undo);
    private void ToggleSound(object? sender,RoutedEventArgs e) { G.Sound=!G.Sound; Commit(); Sound("glass"); }
    private void ToggleLabels(object? sender,RoutedEventArgs e)
    {
        Board.Labels=!Board.Labels;
        Update();
        Hint.Text=Board.Labels ? "Номера цветов включены. У одинаковых цветов один номер." : "Номера цветов выключены.";
    }
}
