using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using AlisGames.Core;
using AlisGames.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using static AlisGames.Core.Workshop;

namespace AlisGames;

public partial class MagicPage : BasePage<MagicViewModel>
{
    internal static string SavePath => PlayerProfiles.Local.SavePath;
    private Workshop G => ViewModel.Game;
    private int Selected => Board.Selected < 0 ? 0 : G[Board.Selected];
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool saveError;
    private int previousStars;
    private int[] previousTrades=[];
    private DispatcherTimer? slide;
    private IEnumerable<int> Triples => new[]{49,54,59,64,81}.Where(i => Tier(i) == 5 && G.Amount(i) >= 3);

    private readonly string saveFile;
    public MagicPage() : this(SavePath) { }

    public MagicPage(string saveFile) : base(new MagicViewModel())
    {
        this.saveFile = saveFile;
        InitializeComponent();
        GameLayout.Adapt(this,Surface);
        try { ViewModel.Game = Workshop.Load(saveFile); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            saveError = true;
        }
        Board.Game = G;
        Board.FadeFinished+=()=>{
            Surface.IsHitTestVisible=true;
            if(pendingLevel>0)
            {
                Show($"Уровень {G.Level}!");
                for(int level=pendingLevel;level<=G.Level;level++) Body.Children.Add(Prize(level));
                pendingLevel=0;
            }
        };
        previousStars = G.Profile.Stars;
        Board.Changed += Update;
        Board.Cooling += Cooldown;
        Board.NoEnergy += () => Fireworks.ShowNotice("нет энергии");
        Board.NoSpace += () => Fireworks.ShowNotice("На поле нет места");
        Board.StorageTarget = Store;
        Board.DragLayer = DragLayer;
        Board.StoreRequested += index =>
        {
            for (int slot=0;slot<G.Slots;slot++)
                if (G.Stored(slot)==0 && G.Transfer(slot,index))
                {
                    Finish();
                    Fireworks.ShowNotice("Предмет на складе");
                    return;
                }
            Fireworks.ShowNotice("На складе нет места");
        };
        Board.CloneTapped += CloneDialog;
        timer.Tick += (_, _) =>
        {
            if (G.ExpireClones()) { Board.CancelExpiredDrag(); Update(true); }
            if (G.Recover()) Stats();
            if (Source(Selected) && !saveError && !G.Full) Hint.Text = SourceInfo(Selected);
            Board.InvalidateVisual();
            refreshDialog?.Invoke();
        };
        AttachedToVisualTree += (_, _) =>
        {
            timer.Start();
            host = TopLevel.GetTopLevel(this);
            if (host != null) host.BackRequested += SystemBack;
        };
        DetachedFromVisualTree += (_, _) =>
        {
            timer.Stop();
            if (host != null) host.BackRequested -= SystemBack;
        };
        Update(false);
        if (saveError) Hint.Text = "Не удалось прочитать сохранение. Запись отключена.";
    }

    private int pendingLevel;
    private TopLevel? host;
    private Action? refreshDialog;
    private void SystemBack(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if(Board.IsFading) return;
        if (Shade.IsVisible) { Close(); return; }
        Show("Вернуться в главное меню?");
        Body.Children.Add(Text("Прогресс сохранится на этом устройстве."));
        Confirm(() => Back(null,e));
    }

    private void ToggleAudio(object? sender, RoutedEventArgs e)
    {
        G.Sound = !G.Sound;
        Update(true);
        if (G.Sound) GameAudio.Play?.Invoke("merge");
    }

    private void Cooldown(int f)
    {
        Show("Перезарядка");
        Body.Children.Add(Icon(SourceId(f),80,G.Rank(f)));
        var hint = Text("");
        Body.Children.Add(hint);
        var skip = ActionButton("", () => { if (G.Skip(f)) Finish(); },true);
        Body.Children.Add(skip);
        refreshDialog = () =>
        {
            int left = G.Remaining(f), price = G.SkipPrice(f);
            if (left == 0) { Close(); Update(false); return; }
            hint.Text = $"{Workshop.Name(SourceId(f))} · осталось {left} с   ·   ◆ {G.Gems}";
            skip.IsEnabled = G.Gems >= price;
            skip.Content = Text($"ϟ  →  ◆ {price}", "#FFE293");
            if (!skip.IsEnabled) hint.Text += $"\nНе хватает ◆ {price-G.Gems}";
        };
        refreshDialog();
    }

    private string SourceInfo(int id)
    {
        if(id==Box) return $"Волшебный ящик · зарядов {G.Charges(Board.Selected)}/20";
        int f = Family(id), wait = G.Remaining(f);
        if(G.NeedsMerge(f)) return G.Amount(id)==2
            ? $"{Workshop.Name(id)} · соедините два одинаковых генератора для улучшения"
            : "Освободите клетку для второго генератора.";
        if (wait > 0) return $"Перезарядка · {wait} с · нажмите для ускорения";
        return G.Energy == 0 ? "Нет энергии. +1 каждую минуту." :
            $"{Workshop.Name(id)} · ур. {G.Rank(f)} · {G.Available(f)}/{G.Capacity(f)} · нажмите или удерживайте";
    }

    private void Stats()
    {
        Audio.Symbol = G.Sound ? "Выключить звук" : "Включить звук";
        Rank.Content = G.Level == 100 ? "Ур. 100 ★" : $"Ур. {G.Level} · {G.Xp}/{G.Needed} XP";
        Experience.Maximum=G.Needed;
        Experience.Value=G.Level==100 ? G.Needed : G.Xp;
        Special.Content = $"◈ {G.Profile.Stars}";
        Balance.Text = $"◆ {G.Gems}";
        ToolTip.SetTip(Cards,$"Джокер ×{G.Jokers} · Волшебный ящик ×{G.Boxes}");
        Power.Text = $"ϟ {G.Energy}/{G.MaxEnergy}";
        ToolTip.SetTip(Store, $"Склад {Enumerable.Range(0,G.Slots).Count(i => G.Stored(i)!=0)}/{G.Slots}");
    }

    private void Update(bool changed)
    {
        if (changed && !saveError)
        {
            G.Profile.WorkshopStarted=true;
            try { G.Save(saveFile); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { saveError = true; }
        }
        if (G.Profile.Stars > previousStars && !saveError)
            Fireworks.ShowReward($"Задание дня  +{G.Profile.Stars-previousStars} ◈");
        previousStars=G.Profile.Stars;
        Stats();
        int id = Selected;
        Remove.IsVisible = id > 0 && id!=Joker && !Source(id);
        Hint.Text = saveError ? "Запись недоступна. Изменения не сохранятся." :
            Source(id) && G.NeedsMerge(Family(id)) ? SourceInfo(id) :
            id==0 && Enumerable.Range(0,4).Any(G.NeedsMerge) ?
                (Enumerable.Range(0,4).Any(f=>G.NeedsMerge(f) && G.Amount(SourceId(f))==2)
                    ? "Соедините одинаковые генераторы в золотых рамках."
                    : "Освободите клетку для второго генератора.") :
            G.Full && (id == 0 || Source(id)) ? "Поле заполнено. Соедините пару или откройте склад." :
            id == 0 ? "Выберите источник, затем нажмите ещё раз или удерживайте." :
            id==Joker ? "Перетащите Джокера на предмет для улучшения или верните карту в хранилище." :
            Source(id) ? SourceInfo(id) :
            $"{Workshop.Name(id)} · {Tier(id)}/{Limit(id)}" +
            (Tier(id) == Limit(id) ? " · Высшая ступень!" : " → " + Workshop.Name(id + 1));
        Board.InvalidateVisual();
        if (changed || Orders.Children.Count == 0) BuildOrders();
    }

    private void Back(object? sender, RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Main);
    private void Close(object? sender = null, RoutedEventArgs? e = null)
    {
        refreshDialog = null;
        Shade.IsVisible = false;
        Surface.IsEnabled = true;
        Body.Children.Clear();
    }
    private void Show(string title)
    {
        refreshDialog = null;
        Board.StopInput();
        Heading.Text = title;
        Body.Children.Clear();
        Scroll.Offset = default;
        Surface.IsEnabled = false;
        Shade.IsVisible = true;
    }
    private static TextBlock Text(string value, string color = "#FFFFFF") => new()
    {
        Text = value, Foreground = Brush.Parse(color), TextWrapping = TextWrapping.Wrap
    };
    private static ItemIcon Icon(int id, int size = 46, int rank = 0) =>
        new() { Item = id, Width = size, Height = size, Rank = rank };
    private static Button ActionButton(object content, Action action, bool active = false)
    {
        var b = new Button { Content = content, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            Background = Brush.Parse(active ? "#127369" : "#51427B") };
        b.Click += (_, _) => action();
        return b;
    }
    private void Finish()
    {
        Close();
        Board.Selected = -1;
        Surface.IsHitTestVisible=!Board.IsFading;
        Update(true);
    }

    private void Confirm(Action action, bool enabled=true)
    {
        var button = new GameButton { Symbol="Подтвердить", Background=Brush.Parse("#157468"),
            IsEnabled=enabled, HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Center, Width=96 };
        button.Opacity = enabled ? 1 : .45;
        button.Click += (_,_) => action();
        Body.Children.Add(button);
    }

    private void SpecialTrade(object? sender, RoutedEventArgs e)
    {
        Show("Особые алмазы");
        Body.Children.Add(Text($"Общий баланс  ◈ {G.Profile.Stars}", "#FFB5F7"));
        Body.Children.Add(Text("Особые алмазы дают за задания дня в главном меню. Выберите награду."));
        void Option(string caption, bool energy)
        {
            var button = ActionButton(caption, () =>
            {
                Show("Подтвердите обмен");
                Body.Children.Add(Text(caption));
                Confirm(() =>
                {
                    if (!G.TradeStar(energy)) return;
                    Finish();
                    if (!saveError) Fireworks.ShowReward(energy ? "+50 энергии" : "+100 алмазов");
                });
            },true);
            button.IsEnabled = !saveError && G.Profile.Stars>0;
            Body.Children.Add(button);
        }
        Option("1 ◈   →   100 ◆   Алмазы",false);
        Option("1 ◈   →   50 ϟ   Энергия",true);
    }

    private void NoSpace()
    {
        Show("На поле нет места");
        Body.Children.Add(Text("Освободите хотя бы одну клетку. Объедините предметы, выполните заказ или перенесите предмет на склад.", "#FFE298"));
    }

    private void CardsDialog(object? sender, RoutedEventArgs e)
    {
        Show("Хранилище карт");
        Body.Children.Add(Text("Нажмите на карту, чтобы достать её. На поле перетащите Джокера на предмет, чтобы повысить его на одну ступень."));
        var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns=5, Rows=2 };
        var face = new Grid();
        face.Children.Add(Icon(Joker,45));
        var count = new Border
        {
            Background=Brush.Parse("#271B46"), CornerRadius=new(7), Padding=new(4,0),
            HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Right,
            VerticalAlignment=Avalonia.Layout.VerticalAlignment.Bottom,
            Child=Text($"×{G.Jokers}","#FFE298")
        };
        face.Children.Add(count);
        var card = ActionButton(face, () =>
        {
            if (G.Jokers==0)
            {
                Show("Купить карту Джокер?");
                Body.Children.Add(Icon(Joker,84));
                Body.Children.Add(Text($"Стоимость {JokerPrice} ◈   ·   Баланс {G.Profile.Stars} ◈"));
                if (G.Profile.Stars<JokerPrice)
                    Body.Children.Add(Text("Особые алмазы дают за задания дня.", "#FFE298"));
                Confirm(() =>
                {
                    if (!G.BuyJoker()) return;
                    Update(true);
                    CardsDialog(sender,e);
                }, !saveError && G.Profile.Stars>=JokerPrice);
                return;
            }
            int i=G.PlaceJoker();
            if (i<0) { NoSpace(); return; }
            Close();
            Board.Selected=i;
            Update(true);
        },G.Jokers>0);
        card.Name="JokerSlot";
        card.HorizontalContentAlignment=Avalonia.Layout.HorizontalAlignment.Stretch;
        card.Padding=new(1);
        card.Margin=new(2);
        card.Height=55;
        grid.Children.Add(card);
        var boxFace=new Grid();
        boxFace.Children.Add(Icon(Box,45));
        boxFace.Children.Add(new Border { HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Right,
            VerticalAlignment=Avalonia.Layout.VerticalAlignment.Bottom, Background=Brushes.MidnightBlue,
            Child=Text($"×{G.Boxes}","#FFE298") });
        var boxSlot=ActionButton(boxFace,()=>{
            if(G.Boxes==0) { Fireworks.ShowNotice("Соберите три скипетра"); return; }
            int index=G.PlaceBox();
            if(index<0) { NoSpace(); return; }
            Close();
            Board.Selected=index;
            Update(true);
        },G.Boxes>0);
        boxSlot.Padding=new(1);
        boxSlot.Margin=new(2);
        boxSlot.Height=55;
        grid.Children.Add(boxSlot);
        for (int i=2;i<10;i++)
            grid.Children.Add(new Border { Background=Brush.Parse("#292047"), CornerRadius=new(12), Margin=new(2), Height=55 });
        Body.Children.Add(grid);
        Body.Children.Add(Text("Волшебный ящик · 20 зарядов за три скипетра."));
        Body.Children.Add(Text("Джокер · за каждый пятый уровень. Если карт нет, нажмите на ячейку для покупки.", "#FFE298"));
        if (Selected==Joker)
            Body.Children.Add(ActionButton("Вернуть выбранную карту", () =>
            {
                if (G.StoreJoker(Board.Selected)) Finish();
            },true));
    }

    private void CloneDialog(int i)
    {
        Show("Купить клон?");
        Body.Children.Add(Icon(G[i],86));
        Body.Children.Add(Text($"{Workshop.Name(G[i])}   ·   ◆ {G.ClonePrice(i)}   ·   Баланс ◆ {G.Gems}"));
        var time = Text("");
        Body.Children.Add(time);
        Confirm(() => { if (G.BuyClone(i)) Finish(); },!saveError && G.Gems>=G.ClonePrice(i));
        refreshDialog = () =>
        {
            if (!G.IsClone(i) || G.SecondsLeft(i)==0) { Close(); return; }
            time.Text = $"Клон исчезнет через {G.SecondsLeft(i)} с. До покупки его можно только перемещать.";
        };
        refreshDialog();
    }

    private void AutoMerge(object? sender, RoutedEventArgs e)
    {
        Show("Автообъединение");
        var (price,lost) = G.PreviewMerge();
        Body.Children.Add(Text(price == 0 ? "Нет доступных пар." :
            $"Объединить все пары, включая новые? Всего слияний — {price}."));
        Body.Children.Add(Text($"Стоимость ◆ {price}   ·   Баланс ◆ {G.Gems}", "#FFE293"));
        foreach (int number in lost)
            Body.Children.Add(Text($"Заказ {number} станет недоступен. Слияние израсходует нужные предметы.", "#FFBC89"));
        if (price > G.Gems) Body.Children.Add(Text("(Недостаточно алмазов)", "#FF7887"));
        Confirm(() =>
        {
            int balance = G.Profile.Stars;
            if (!G.MergeAll(price)) return;
            Board.StopInput();
            Finish();
            if (G.Profile.Stars == balance) Fireworks.ShowReward($"Слияний · {price}");
            if (G.Sound) GameAudio.Play?.Invoke("merge");
        },price>0 && G.Gems>=price);
    }

    private void RestartGame(object? sender, RoutedEventArgs e)
    {
        Show("Начать мастерскую заново?");
        Body.Children.Add(Text("Уровень, поле, склад, карты, алмазы и энергия будут сброшены. Отменить это действие нельзя.", "#FFABAC"));
        Body.Children.Add(Text("Родительский пароль и настройка звука сохранятся."));
        Confirm(() =>
        {
            var fresh = G.Restart();
            try { fresh.Save(saveFile); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Body.Children.Add(Text("Не удалось сохранить новую игру.", "#FF7887"));
                return;
            }
            Board.ResetVisuals();
            ViewModel.Game = Board.Game = fresh;
            Close();
            Orders.Children.Clear();
            Update(false);
        },!saveError);
    }

    private void Discard(object? sender, RoutedEventArgs e)
    {
        if (Selected == 0 || Source(Selected)) return;
        Show("Убрать предмет?");
        Body.Children.Add(Text(Workshop.Name(Selected)));
        Confirm(() => { G.Remove(Board.Selected); Finish(); });
    }

    private void BuildOrders()
    {
        Orders.Children.Clear();
        BuildTrades();
        foreach (int i in G.OrderIndices)
        {
            int collected = G.Collected(i), required = G.Length(i);
            bool ready = collected == required;
            var pair = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 3 };
            for (int j = 0; j < required; j++)
            {
                bool present = G.Ready(i,j);
                var item = Icon(G.Request(i,j),49);
                item.Opacity = present ? 1 : .60;
                pair.Children.Add(new Border { Child = item, CornerRadius = new(12),
                    Background = Brush.Parse(present ? "#237F74" : "#30254F") });
            }
            var box = new StackPanel { Spacing = 3 };
            box.Children.Add(pair);
            var caption = Text((i==BoxOrder ? "×3 " : "") + (ready ? "✓ " : $"{collected}/{required}  ") + Reward(i), "#FFE198");
            caption.FontSize = 12;
            box.Children.Add(new Viewbox { Child=caption, Width=105, Height=16, StretchDirection=StretchDirection.DownOnly });
            Orders.Children.Add(ActionButton(box, () => Order(i), ready));
        }
    }
    private string Reward(int i) => $"+{G.Points(i)} XP" + (G.Bonus(i)>0 ? $"  ◆{G.Bonus(i)}" : "") +
        (G.Bonus(i,true)>0 ? $"  ϟ{G.Bonus(i,true)}" : "");
    private void Order(int i)
    {
        int collected = G.Collected(i);
        Show($"Заказ {i+1}  ·  {collected}/{G.Length(i)}");
        for (int j=0;j<G.Length(i);j++)
        {
            int id = G.Request(i,j);
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(Icon(id));
            row.Children.Add(Text((G.GivesEnergy(i,j) ? "ϟ " : "◆ ")+G.ItemReward(i,j),"#FFDC83"));
            row.Children.Add(Text(Workshop.Name(id) + (G.Ready(i,j) ? " ✓" : " · нужен ещё")));
            Body.Children.Add(new Viewbox { Child = row, StretchDirection = StretchDirection.DownOnly });
        }
        Body.Children.Add(Text("Награда  " + Reward(i), "#FFDE8C"));
        Body.Children.Add(Text(G.Ready(i) ? "Передать предметы и получить награду?" : "Соберите предметы на поле."));
        Confirm(() =>
        {
            int old = G.Level;
            string earned = Reward(i);
            int before = G.Profile.Stars;
            if (!Board.Consume(()=>G.Complete(i)))
            {
                BuildOrders();
                Order(i);
                return;
            }

            if (G.Sound) GameAudio.Play?.Invoke("order");
            Finish();
            Fireworks.ShowReward(earned + (G.Profile.Stars > before ? $"  +{G.Profile.Stars-before} ◈" : ""));
            if(G.Level>old) pendingLevel=old+1;
        },G.Ready(i));
    }

    private Control Prize(int level)
    {

        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
        var number = Text((level <= G.Level ? "✓ " : "") + level, "#FFD878");
        number.Width = 48;
        row.Children.Add(number);
        void AddIcon(string path, string color, string value)
        {
            var icon = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(path), Fill = Brush.Parse(color), Stroke = Brushes.White,
                StrokeThickness = 1, Width = 24, Height = 26, Stretch = Stretch.Uniform,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
            row.Children.Add(icon);
            var amount = Text(value);
            amount.Width = 46;
            row.Children.Add(amount);
        }
        AddIcon("M14 1 L2 16 H10 L6 29 24 10 H15 L20 1Z", "#FFB42B", "100");
        AddIcon("M1 10 L7 2 H21 L27 10 14 26Z M1 10 H27 M7 2 L14 26 21 2", "#4BC9FF", LevelGems(level).ToString());
        for (int f=0; f<4; f++)
            if (RankAt(f,level)>RankAt(f,level-1)) row.Children.Add(Icon(SourceId(f),46,RankAt(f,level)));
        if (level%5==0) row.Children.Add(Icon(Joker,46));
        return new Border { Background = Brush.Parse(level <= G.Level ? "#285560" : "#47376C"),
            CornerRadius = new(12), Padding = new(9,5), Height = 58,
            Child = new Viewbox { Child = row, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Left } };
    }
    private void Levels(object? sender, RoutedEventArgs e)
    {
        Show("Награды уровней");
        Body.Children.Add(Text("Каждый уровень повышает предел энергии на 5. Каждый пятый уровень даёт карту Джокер."));
        Body.Children.Add(Text("Для улучшения соедините два одинаковых генератора на поле. До объединения оба не работают."));
        if (G.Level == 100) Body.Children.Add(Text("Все награды получены!"));
        for (int l=G.Level+1;l<=100;l++)
            Body.Children.Add(Prize(l));
    }

    private void BuildTrades()
    {
        slide?.Stop();
        var current=Triples.ToArray();
        var changing=new List<(Border Host,bool Enter)>();
        foreach(int id in previousTrades.Union(current).OrderBy(x=>x))
        {
            bool enter=current.Contains(id);
            var row=new StackPanel { Orientation=Avalonia.Layout.Orientation.Horizontal, Spacing=3 };
            for(int j=0;j<3;j++) row.Children.Add(Icon(id,49));
            var content=new StackPanel { Spacing=2 };
            content.Children.Add(row);
            content.Children.Add(id==Scepter ? Icon(Box,18) : Text("+100 ◆   +10 ϟ","#FFE198"));
            var button=ActionButton(content,()=>{
                if(!Board.Consume(()=>G.Exchange(id))) return;
                if(G.Sound) GameAudio.Play?.Invoke("order");
                Finish();
                Fireworks.ShowReward(id==Scepter ? "Волшебный ящик в хранилище" : "+100 ◆   +10 ϟ");
            },true);
            Avalonia.Automation.AutomationProperties.SetName(button,"Обмен тройки");
            button.Width=175;
            var host=new Border { Child=button, ClipToBounds=true, IsHitTestVisible=enter };
            Orders.Children.Add(host);
            if(enter!=previousTrades.Contains(id)) changing.Add((host,enter));
        }
        previousTrades=current;
        if(changing.Count==0) return;
        if(changing.Any(x=>x.Enter)) OrderScroll.Offset=default;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var timer=slide=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(16) };
        void Frame()
        {
            double u=Math.Min(1,watch.Elapsed.TotalMilliseconds/260);
            foreach(var (host,enter) in changing)
            {
                double a=enter ? 1-Math.Pow(1-u,3) : Math.Pow(1-u,3);
                host.Width=175*a;
                host.Opacity=a;
                if(!enter && u>=1) Orders.Children.Remove(host);
            }
            if(u>=1) timer.Stop();
        }
        timer.Tick+=(_,_)=>Frame();
        timer.Start();
        Frame();
    }

    private void Storage(object? sender, RoutedEventArgs e)
    {
        Show($"Хранилище · {G.Slots}/10");
        bool selected = Selected > 0 && Selected!=Joker && !Source(Selected);
        Body.Children.Add(Text(selected ? $"Выбрано «{Workshop.Name(Selected)}». Нажмите на пустое место." :
            "Выберите предмет на поле перед открытием склада. Нажмите на сохранённый предмет, чтобы вернуть его на поле."));
        var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = 5, Rows = 2 };
        foreach (int slot in Enumerable.Range(0,10))
        {
            int id = G.Stored(slot);
            var b = ActionButton(id > 0 ? Icon(id,49) : Text(slot < G.Slots ? "+" : "×"), () =>
            {
                if (id>0 && G.Full) { NoSpace(); return; }
                if (G.Transfer(slot,Board.Selected)) Finish();
            },slot < G.Slots);
            b.Padding = new(1);
            b.Margin = new(2);
            b.Height = 55;
            b.IsEnabled = slot<G.Slots && (id>0 || selected);
            grid.Children.Add(b);
        }
        Body.Children.Add(grid);
        if (G.Full) Body.Children.Add(Text("Для возврата освободите клетку на поле."));
        if (G.Slots == 10) return;
        Body.Children.Add(Text($"Открыть место за ◆ {G.Price}  ·  есть {G.Gems}"));
        var buy = ActionButton($"+    ◆ {G.Price}", () =>
        {
            if (G.Unlock()) { Update(true); Storage(null,e); }
        });
        buy.IsEnabled = G.Gems >= G.Price;
        if (G.Gems < G.Price) buy.Content = Text($"Место за ◆ {G.Price} · не хватает {G.Price - G.Gems}", "#FFE19B");
        Body.Children.Add(buy);
    }

    private void Book(object? sender, RoutedEventArgs e)
    {
        Show("Коллекции");
        Body.Children.Add(Text("Нажмите на предмет, чтобы узнать его название. Нижние пять предметов доступны со 2-го уровня источника."));
        foreach (int f in Enumerable.Range(0,5).OrderByDescending(f => Selected>0 && Family(Selected)==f))
        {
            int rank = G.Rank(f);
            Body.Children.Add(Text($"{Workshop.Name(SourceId(f))} · ур. {rank}/{(f==4 ? 6 : RankAt(f,100))}", "#FFDD93"));
            var label = Text(rank switch
            {
                0 => $"Откроется на уровне {Enumerable.Range(1,10).First(l => RankAt(f,l)>0)}",
                1 => "Только основная коллекция · ур. 1",
                2 => "Обе коллекции · ур. 1",
                3 => "Обе коллекции · ур. 1 или 2",
                4 => "Обе коллекции · ур. 1, 2 или 3",
                5 => "Обе коллекции · ур. 1–4 · шанс ур. 4 — 5%",
                _ => "Обе коллекции · ур. 1–4 · шанс ур. 4 — 10%"
            });
            var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = 5 };
            for (int j=0;j<15;j++)
            {
                int id = j < 10 ? SourceId(f)+j+1 : Secondary(f)+j-10;
                var b = ActionButton(Icon(id,44), () => label.Text = $"{Workshop.Name(id)} · {Tier(id)}/{Limit(id)}",id==Selected);
                b.Opacity = rank==0 || j>=10 && rank==1 ? .55 : 1;
                b.Margin = new(1);
                b.Padding = new(0);
                grid.Children.Add(b);
            }
            Body.Children.Add(grid);
            Body.Children.Add(label);
        }
    }

    private void ParentRefill(object? sender, RoutedEventArgs e)
    {
        if (saveError) { Fireworks.ShowNotice("Сохранение недоступно"); return; }
        Show(G.HasPassword ? "Пополнение мастерской" : "Задайте родительский пароль");
        Body.Children.Add(new ParentForm(G,ApplicationPage.Magic, result =>
        {
            Close();
            if (result==null) { Fireworks.ShowNotice("Неверный пароль"); return; }
            Update(true);
            if (saveError) return;
            if (result.Length==0) ParentRefill(sender,e);
            else Fireworks.ShowNotice(result);
        }));
    }
}
