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
    private readonly Dictionary<int,double> positions=new();
    private readonly HashSet<int> previouslyReady=new();
    private DispatcherTimer? slide;
    private IEnumerable<int> Triples => new[]{49,54,59,64,81}.Where(i => Tier(i) == 5 && G.Amount(i) >= 3);

    private readonly string saveFile;
    public MagicPage() : this(SavePath) { }

    public MagicPage(string saveFile) : base(new MagicViewModel())
    {
        this.saveFile = saveFile;
        InitializeComponent();
        DialogBackdrop.Bind(Shade,DismissButton,()=>Close(null,new RoutedEventArgs()));
        // Keep the phone's five rows, including the separate scrolling order strip.
        if(!OperatingSystem.IsAndroid() && Surface.Parent is Grid layoutRoot)
        {
            layoutRoot.Children.Remove(Surface);
            var frame=new Viewbox { Child=Surface };
            layoutRoot.Children.Insert(0,frame);
            SizeChanged+=(_,args)=>{
                var size=args.NewSize;
                if(size.Width<=0 || size.Height<=0) return;
                double height=Math.Clamp(size.Height,560,900);
                Surface.Height=height-12;
                Surface.Width=Math.Max(1,Math.Min(660,height*size.Width/size.Height)-12);
            };
        }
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
        Board.Redeemed+=id=>{
            if(G.Sound) GameAudio.Play?.Invoke("order");
            Fireworks.ShowReward(ResourcePrize(id));
        };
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
            slide?.Stop();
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
            var message = $"{Workshop.Name(SourceId(f))} · осталось {left} с   ·   ◆ {G.Gems}";
            skip.IsEnabled = G.Gems >= price;
            skip.Content = Text($"ϟ  →  ◆ {price}", "#FFE293");
            hint.Text=skip.IsEnabled ? message : message+$"\nНе хватает ◆ {price-G.Gems}";
        };
        refreshDialog();
    }

    static string ResourcePrize(int id)=>$"+{ResourceValue(id)} {(id<88 ? "◆" : "ϟ")}";
    private string SourceInfo(int id)
    {
        if(id is Box or ResourceBox) return $"{Workshop.Name(id)} · зарядов {G.Charges(Board.Selected)}/20";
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
        if(G.Level==100) Rank.Content="Ур. 100 ★";
        else
        {
            var levelLine=new StackPanel { Orientation=Avalonia.Layout.Orientation.Horizontal, Spacing=4 };
            levelLine.Children.Add(Text($"Ур. {G.Level} ·","#FFDC81"));
            levelLine.Children.Add(Text($"{G.Xp}/{G.Needed} XP",XpColor));
            Rank.Content=levelLine;
        }
        Experience.Maximum=G.Needed;
        Experience.Value=G.Level==100 ? G.Needed : G.Xp;
        Special.Content = $"◈ {G.Profile.Stars}";
        Currency.Set(Balance,$"◆ {G.Gems}");
        ToolTip.SetTip(Cards,$"Джокер ×{G.Jokers} · Волшебный ящик ×{G.Boxes} · Ресурсный бонус ×{G.ResourceBoxes}");
        Power.Text = $"ϟ {G.Energy}/{G.MaxEnergy}";
        ToolTip.SetTip(Store, $"Склад {Enumerable.Range(0,G.Slots).Count(i => G.Stored(i)!=0)}/{G.Slots}");
    }

    private void Update(bool changed)
    {
        if(changed) Board.ResetHint();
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
            G.Full && (id == 0 || Source(id)) ? "Поле заполнено. Соедините пару или перетащите предмет на склад." :
            id == 0 ? "Выберите источник, затем нажмите ещё раз или удерживайте." :
            id==Joker ? "Перетащите Джокера на предмет для улучшения или верните карту в хранилище." :
            IsResource(id) ? $"{Workshop.Name(id)} · Нажмите дважды для обмена на {ResourcePrize(id)}" :
            Source(id) ? SourceInfo(id) :
            $"{Workshop.Name(id)} · {Tier(id)}/{Limit(id)}" +
            (Tier(id) == Limit(id) ? " · Высшая ступень!" : " → " + Workshop.Name(id + 1));
        Board.InvalidateVisual();
        if (changed || Orders.Children.Count == 0) BuildOrders();
    }

    private void Back(object? sender, RoutedEventArgs e) => IoC.Application.GoToPage(ApplicationPage.Main);
    private void Close(object? sender = null, RoutedEventArgs? e = null)
    {
        Board.ResetHint();
        refreshDialog = null;
        Shade.IsVisible = false;
        Surface.IsEnabled = true;
        Body.Children.Clear();
    }
    private void Show(string title)
    {
        refreshDialog = null;
        Board.ResetHint();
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
                    if (!saveError) Fireworks.ShowReward(energy ? "+50 энергии" : "+100 ◆");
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
        foreach(int source in new[]{Box,ResourceBox})
        {
            bool resource=source==ResourceBox;
            int amount=resource ? G.ResourceBoxes : G.Boxes;
            var boxFace=new Grid();
            boxFace.Children.Add(Icon(source,45));
            boxFace.Children.Add(new Border { HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Right,
                VerticalAlignment=Avalonia.Layout.VerticalAlignment.Bottom, Background=Brushes.MidnightBlue,
                Child=Text($"×{amount}","#FFE298") });
            var slot=ActionButton(boxFace,()=>{
                if(amount==0) { Fireworks.ShowNotice(resource ? "Соберите три солнечных доспеха" : "Соберите три скипетра"); return; }
                int index=G.PlaceBox(resource);
                if(index<0) { NoSpace(); return; }
                Close();
                Board.Selected=index;
                Update(true);
            },amount>0);
            slot.Padding=new(1);
            slot.Margin=new(2);
            slot.Height=55;
            grid.Children.Add(slot);
        }
        for (int i=3;i<10;i++)
            grid.Children.Add(new Border { Background=Brush.Parse("#292047"), CornerRadius=new(12), Margin=new(2), Height=55 });
        Body.Children.Add(grid);
        Body.Children.Add(Text("Ресурсный бонус · 20 зарядов за три солнечных доспеха. Нажмите на выпавший предмет дважды для обмена."));
        Body.Children.Add(Text("Волшебный ящик · 20 зарядов за три скипетра."));
        Body.Children.Add(Text("Джокер · за каждый третий уровень. Если карт нет, нажмите на ячейку для покупки.", "#FFE298"));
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
            Board.ResetHint();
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
            positions.Clear();
            previouslyReady.Clear();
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

    private const string XpColor="#80F59D", GemColor="#86E6FF", EnergyColor="#FFE38D";
    private StackPanel PrizeLine(int key, bool ready)
    {
        var line=new StackPanel { Orientation=Avalonia.Layout.Orientation.Horizontal, Spacing=5,
            HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Center };
        void Part(string label,string color)
        {
            var value=Text(label,color);
            value.FontSize=12;
            value.FontWeight=FontWeight.SemiBold;
            value.VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center;
            line.Children.Add(value);
        }
        if(ready) Part("✓",XpColor);
        if(key==Scepter) line.Children.Add(Icon(Box,18));
        else
        {
            bool trade=key>BoxOrder;
            if(key==BoxOrder) Part("×3","#FFFFFF");
            if(!trade) Part($"+{G.Points(key)} XP",XpColor);
            int gems=key==Armor ? 1000 : trade ? TradeGems : G.Bonus(key);
            int energy=key==Armor ? 100 : trade ? 10 : G.Bonus(key,true);
            if(gems>0) Part($"◆{gems}",GemColor);
            if(energy>0) Part($"ϟ{energy}",EnergyColor);
            if(key==Armor) line.Children.Add(Icon(ResourceBox,20));
        }
        return line;
    }

    static readonly IBrush CompleteItem=Brush.Parse("#237F74"),PartialItem=Brush.Parse("#1978B3");
    private Button OrderCard(int key,bool ready)
    {
        bool trade=key>BoxOrder;
        int count=trade ? 3 : G.Length(key);
        var items=new StackPanel { Orientation=Avalonia.Layout.Orientation.Horizontal,Spacing=3,
            HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Center };
        for(int j=0;j<count;j++)
        {
            bool present=trade || G.Ready(key,j);
            int item=trade ? key : G.Request(key,j);
            if(present && (ready || Board.OrderColors[item]==null))
                Board.OrderColors[item]=ready ? CompleteItem : PartialItem;
            var icon=Icon(item,49);
            icon.Opacity=present ? 1 : .60;
            items.Children.Add(new Border { Child=icon,CornerRadius=new(12),
                Background=ready ? CompleteItem : present ? PartialItem : Brush.Parse("#30254F") });
        }
        var content=new StackPanel { Spacing=3 };
        content.Children.Add(items);
        content.Children.Add(PrizeLine(key,ready));
        var button=ActionButton(content,()=>{
            if(!trade) { Order(key); return; }
            if(!Board.Consume(()=>G.Exchange(key))) return;
            if(G.Sound) GameAudio.Play?.Invoke("order");
            Finish();
            Fireworks.ShowReward(key==Scepter ? "Волшебный ящик в хранилище" : key==Armor ? "+1000 ◆   +100 ϟ   Ресурсный бонус" : $"+{TradeGems} ◆   +10 ϟ");
        },ready);
        button.HorizontalContentAlignment=Avalonia.Layout.HorizontalAlignment.Center;
        button.Padding=new(8,5);
        button.Height=82;
        button.Tag=key;
        if(trade) Avalonia.Automation.AutomationProperties.SetName(button,"Обмен тройки");
        content.Measure(Size.Infinity);
        button.Width=Math.Max(count==3 ? 175 : 126,Math.Ceiling(content.DesiredSize.Width)+20);
        return button;
    }

    private (int key,int item,bool present)[] shownItems=[];

    private IEnumerable<(int key,int item,bool present)> OrderItems()
    {
        foreach(int key in Triples) yield return (key,key,true);
        foreach(int key in G.OrderIndices)
            for(int j=0;j<G.Length(key);j++)
                yield return (key,G.Request(key,j),G.Ready(key,j));
    }

    private void BuildOrders()
    {
        // A move unrelated to orders must not recreate cards or interrupt their slide.
        var items=OrderItems().ToArray();
        if(Orders.Children.Count>0 && shownItems.SequenceEqual(items)) return;
        shownItems=items;
        slide?.Stop();
        bool Ready(int key)=>key>BoxOrder || G.Ready(key);
        Array.Clear(Board.OrderColors);
        Board.InvalidateVisual();
        var keys=Triples.Concat(G.OrderIndices).OrderByDescending(Ready).ToArray();
        var old=positions.ToDictionary(p=>p.Key,p=>p.Value);
        var exiting=Orders.Children.OfType<Button>().Where(b=>b.Tag is int k && !keys.Contains(k) && old.ContainsKey(k)).ToArray();
        Orders.Children.Clear();
        positions.Clear();
        var moving=new List<(Button Card,TranslateTransform Shift,double Delta,bool Enter,bool Exit)>();
        double x=0;
        bool reveal=false;
        foreach(int key in keys)
        {
            bool ready=Ready(key);
            var card=OrderCard(key,ready);
            Orders.Children.Add(card);
            positions[key]=x;
            bool exists=old.TryGetValue(key,out double before);
            if(ready && !previouslyReady.Contains(key)) reveal=true;
            if(old.Count>0 && (!exists || before!=x))
            {
                var shift=new TranslateTransform();
                card.RenderTransform=shift;
                card.ZIndex=ready ? 1 : 0;
                moving.Add((card,shift,exists ? before-x : -card.Width,!exists,false));
            }
            x+=card.Width+Orders.Spacing;
        }
        previouslyReady.Clear();
        previouslyReady.UnionWith(keys.Where(Ready));
        double scrollFrom=reveal ? OrderScroll.Offset.X : 0;
        foreach(var card in exiting)
        {
            card.IsHitTestVisible=false;
            var shift=new TranslateTransform();
            card.RenderTransform=shift;
            card.ZIndex=2;
            Orders.Children.Add(card);
            moving.Add((card,shift,old[(int)card.Tag!]-x,false,true));
            x+=card.Width+Orders.Spacing;
        }
        if(moving.Count==0 && scrollFrom==0) return;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var animation=slide=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(16) };
        void Frame()
        {
            double u=Math.Min(1,watch.Elapsed.TotalMilliseconds/300);
            double remain=Math.Pow(1-u,3);
            if(scrollFrom>0) OrderScroll.Offset=new Vector(scrollFrom*remain,0);
            foreach(var (card,shift,delta,enter,exit) in moving)
            {
                shift.X=exit ? delta-card.Width*(1-remain) : delta*remain;
                card.Opacity=exit ? remain : enter ? 1-remain : 1;
                if(exit && u>=1) Orders.Children.Remove(card);
            }
            if(u>=1) animation.Stop();
        }
        animation.Tick+=(_,_)=>Frame();
        animation.Start();
        Frame();
    }
    private string Reward(int i) => $"+{G.Points(i)} XP" + (G.Bonus(i)>0 ? $"  ◆{G.Bonus(i)}" : "") +
        (G.Bonus(i,true)>0 ? $"  ϟ{G.Bonus(i,true)}" : "");
    private void Order(int i)
    {
        Show($"Заказ {i+1}");
        for (int j=0;j<G.Length(i);j++)
        {
            int id = G.Request(i,j);
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(Icon(id));
            row.Children.Add(Text("◆ "+G.ItemReward(i,j),GemColor));
            row.Children.Add(Text("ϟ "+G.ItemReward(i,j,true),EnergyColor));
            row.Children.Add(Text(Workshop.Name(id) + (G.Ready(i,j) ? " ✓" : " · нужен ещё")));
            Body.Children.Add(new Viewbox { Child = row, StretchDirection = StretchDirection.DownOnly });
        }
        Body.Children.Add(PrizeLine(i,false));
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
            var amount = Text(value,color);
            amount.Width = 46;
            row.Children.Add(amount);
        }
        AddIcon("M14 1 L2 16 H10 L6 29 24 10 H15 L20 1Z", EnergyColor, "100");
        AddIcon("M1 10 L7 2 H21 L27 10 14 26Z M1 10 H27 M7 2 L14 26 21 2", GemColor, LevelGems(level).ToString());
        for (int f=0; f<4; f++)
            if (RankAt(f,level)>RankAt(f,level-1)) row.Children.Add(Icon(SourceId(f),46,RankAt(f,level)));
        if (level%3==0) row.Children.Add(Icon(Joker,46));
        return new Border { Background = Brush.Parse(level <= G.Level ? "#285560" : "#47376C"),
            CornerRadius = new(12), Padding = new(9,5), Height = 58,
            Child = new Viewbox { Child = row, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Left } };
    }
    private void Levels(object? sender, RoutedEventArgs e)
    {
        Show("Награды уровней");
        Body.Children.Add(Text("Каждый уровень повышает предел энергии на 5. Каждый третий уровень даёт карту Джокер."));
        Body.Children.Add(Text("Для улучшения соедините два одинаковых генератора на поле. До объединения оба не работают."));
        if (G.Level == 100) Body.Children.Add(Text("Все награды получены!"));
        for (int l=G.Level+1;l<=100;l++)
            Body.Children.Add(Prize(l));
    }

    private void Storage(object? sender, RoutedEventArgs e)
    {
        Show($"Хранилище · {G.Slots}/10");
        Body.Children.Add(Text("Перетащите предмет с поля на значок склада. Чтобы вернуть предмет на поле, нажмите на него здесь."));
        var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = 5, Rows = 2 };
        foreach (int slot in Enumerable.Range(0,10))
        {
            int id = G.Stored(slot);
            var b = ActionButton(id > 0 ? Icon(id,49) : slot<G.Slots ? new Border() :
                new Avalonia.Controls.Shapes.Path { Data=Geometry.Parse("M5 11 V7 A7 7 0 0 1 19 7 V11 M2 11 H22 V26 H2 Z M12 16 V21"),
                    Stroke=Brushes.Gold,StrokeThickness=2.5,Width=24,Height=29 }, () =>
            {
                if (id>0 && G.Full) { NoSpace(); return; }
                if (id>0 && G.Transfer(slot,-1)) Finish();
            },slot < G.Slots);
            b.Padding = new(1);
            b.Margin = new(2);
            b.Height = 55;
            b.IsEnabled = slot<G.Slots && id>0;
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
        foreach (int f in Enumerable.Range(0,6).OrderByDescending(f => Selected>0 && Family(Selected)==f))
        {
            if(f==5)
            {
                var info=Text("Двойное нажатие обменивает предмет на алмазы или энергию.");
                var items=new Avalonia.Controls.Primitives.UniformGrid { Columns=5 };
                Body.Children.Add(Text("Ресурсный бонус · 20 зарядов","#FFDD93"));
                foreach(int item in Enumerable.Range(83,10))
                    items.Children.Add(ActionButton(Icon(item,44),()=>info.Text=$"{Workshop.Name(item)} · {ResourcePrize(item)}",item==Selected));
                Body.Children.Add(items);
                Body.Children.Add(info);
                continue;
            }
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
