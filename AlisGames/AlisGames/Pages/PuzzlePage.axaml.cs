using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AlisGames.Core;

namespace AlisGames;

public partial class PuzzlePage:BasePage
{
    static readonly string[] Names=["Животные","Природа","Автомобили","Игрушки","Сказочные существа",
        "Мультяшки для детей","Мультяшки для взрослых","Мои картинки"];
    static readonly string[] Ranks=["Лёгкий","Средний","Сложный","Эксперт","Мастер","Гроссмейстер"];
    readonly Workshop save;
    readonly string path;
    string Album=>path+".pictures";
    PuzzleGame G=>save.Puzzle;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly List<Bitmap> resources=[];
    IImage? picture;
    int group=-1,chosen=-1;
    Action? accept;
    TopLevel? host;
    public PuzzlePage():this(MagicPage.SavePath) {}
    public PuzzlePage(string file)
    {
        InitializeComponent();
        path=file;
        DialogBackdrop.Bind(Shade,Cancel,()=>Close(null,null));
        try { save=Workshop.Load(path); }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            save=new Workshop();
            Ask("Ошибка чтения","Сохранение недоступно. Данные оставлены без изменений.","В меню",Menu,false);
            return;
        }
        Board.Changed+=joined=>{
            if(G.Sound) GameAudio.Play?.Invoke(!G.Active ? "tripleWin" : joined ? "merge" : "tile");
            if(!Commit()) return;
            if(!G.Active)
            {
                int prize=PuzzleGame.Prizes[G.Difficulty];
                Confetti.ShowReward($"+{prize} ◆");
                Ask("Картина собрана!",$"Награда  ◆ {prize}    ·    Баланс  ◆ {G.Gems}","К картинкам",()=>AlbumView(group),false,picture);
                if(ParentPanel.Content is Image photo) Celebrate(photo);
            }
        };
        timer.Tick+=(_,_)=>{ if(G.Recover()) Commit(); else Update(); };
        AttachedToVisualTree+=(_,_)=>{
            host=TopLevel.GetTopLevel(this);
            if(host!=null) host.BackRequested+=Back;
            timer.Start();
        };
        DetachedFromVisualTree+=(_,_)=>{
            timer.Stop();
            if(host!=null) host.BackRequested-=Back;
            ClearArt();
        };
        SizeChanged+=(_,_)=>ResizeCards();
        if(G.Active) group=Math.Min(7,G.ImageId/25);
        Update();
        if(G.Active)
        {
            chosen=G.ImageId;
            try { picture=Load(chosen); Play(); }
            catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
            {
                Ask("Картинка недоступна","Восстановите файл альбома или завершите эту партию без награды.",
                    "Завершить",()=>{G.End(); if(Commit()) Groups();},false);
                Cancel.IsVisible=true;
                missing=true;
            }
        }
        else Groups();
    }
    bool missing;
    void Back(object? sender,RoutedEventArgs e)
    {
        e.Handled=true;
        if(Shade.IsVisible) { if(Cancel.IsVisible) Close(null,null); }
        else Up(null,e);
    }
    void Menu()=>IoC.Application.GoToPage(ApplicationPage.Main);
    void Home(object? sender,RoutedEventArgs e)=>Menu();
    void Up(object? sender,RoutedEventArgs e)
    {
        if(G.Active || group<0) Menu();
        else if(chosen>=0) AlbumView(group);
        else Groups();
    }
    bool Commit()
    {
        try { save.Save(path); Update(); return true; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            Ask("Ошибка записи","Проверьте свободное место. Последний ход не сохранён.","Повторить",()=>{if(Commit() && !G.Active) Groups();},false);
            return false;
        }
    }
    void Update()
    {
        Currency.Set(Balance,$"◆ {G.Gems}");
        Stars.Content=$"◈ {save.Profile.Stars}";
        int s=G.NextAttempt;
        Lives.Content=$"♥ {G.Attempts}/5"+(s==0 ? "  +" : $"  {s/3600}:{s/60%60:00}:{s%60:00}  +");
        Audio.Symbol=G.Sound ? "Выключить звук" : "Включить звук";
        if(G.Active) Title.Text=$"{Names[group]}   ·   {G.Parts.Length} деталей   ·   Соединения  {G.Joined}/{G.Parts.Length-1}";
    }
    void ClearArt()
    {
        Gallery.Children.Clear();
        picture=null;
        foreach(var item in resources) item.Dispose();
        resources.Clear();
    }
    Bitmap Keep(Bitmap value) { resources.Add(value); return value; }
    string FileFor(int id)=>Path.Combine(Album,id+".png");
    IImage Load(int id)
    {
        if(id<175) return Keep(PuzzlePictures.FullPicture(id));
        return Keep(new Bitmap(FileFor(id)));
    }
    void Browse(string text)
    {
        Scroll.IsVisible=true; Board.IsVisible=Actions.IsVisible=false;
        Previous.IsVisible=group>=0;
        Title.Text=text;
        Scroll.Offset=default;
        ClearArt();
    }
    void ResizeCards()
    {
        double width=Math.Clamp(Bounds.Width-36,140,1120);
        int cols=Math.Clamp((int)(width/162),width>=284 ? 2 : 1,chosen>=0 ? 3 : group<0 ? 4 : 5);
        if(group<0 && cols==3) cols=width>=600 ? 4 : 2;
        Gallery.Width=width;
        Gallery.ItemWidth=Math.Floor(width/cols);
        foreach(var card in Gallery.Children.OfType<Button>())
            card.Width=Gallery.ItemWidth-10;
    }
    static readonly IBrush[] ColorsByRank=new[]{"#AEF875","#FFE064","#FFAA60","#FF90DD","#B6ACFF","#FF8585"}.Select(Brush.Parse).ToArray();
    void Card(IImage? image,string name,string detail,Action action,bool locked=false,int rank=-1,int badges=-1)
    {
        var stack=new StackPanel {Spacing=4,IsHitTestVisible=false};
        var frame=new Grid{Height=108,ClipToBounds=true};
        if(image!=null) frame.Children.Add(new Image{Source=image,Stretch=Stretch.UniformToFill,Opacity=locked ? .45 : 1});
        if(locked)
            frame.Children.Add(new Avalonia.Controls.Shapes.Path{
                Data=Geometry.Parse("M6 16 V10 A9 9 0 0 1 24 10 V16 M2 16 H28 V36 H2 Z M15 23 V29"),
                Stroke=Brushes.Gold,StrokeThickness=3,Width=34,Height=40,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        else if(image==null)
            frame.Children.Add(new TextBlock{Text="+",FontSize=48,Foreground=Brushes.Aquamarine,HorizontalAlignment=HorizontalAlignment.Center});
        stack.Children.Add(frame);
        foreach(var line in badges<0 ? new[]{name,detail} : new[]{name})
            stack.Children.Add(new Viewbox {StretchDirection=StretchDirection.DownOnly,Height=line==name ? 22 : 18,
                Child=new TextBlock{Text=line,FontWeight=FontWeight.Bold,FontSize=line==name ? 16 : 14,
                    Foreground=line==name ? rank<0 ? Brushes.White : ColorsByRank[rank] : Brushes.Aquamarine}});
        if(badges>=0)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=4};
            for(int d=0;d<6;d++)
            {
                bool won=(badges&(1<<d))!=0;
                row.Children.Add(new TextBlock{Text=won ? "★" : "☆",Foreground=ColorsByRank[d],Opacity=won ? 1 : .65,FontSize=16});
            }
            stack.Children.Add(new Viewbox{Height=18,Child=row,StretchDirection=StretchDirection.DownOnly});
        }
        var card=new Button{Content=stack,Margin=new Thickness(5),Padding=new Thickness(7),
            HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=Brush.Parse(locked ? "#302944" : "#403B70")};
        card.Click+=(_,_)=>action();
        Gallery.Children.Add(card);
    }
    void Groups()
    {
        group=chosen=-1; Browse("Пазлы  ·  Выберите коллекцию");
        for(int i=0;i<7;i++)
        {
            int k=i;
            Card(Keep(PuzzlePictures.Preview(i*25)),Names[i],
                $"Открыто {Enumerable.Range(i*25,25).Count(G.Available)} из 25",()=>AlbumView(k));
        }
        Card(null,Names[7],"С устройства",()=>AlbumView(7));
        ResizeCards();
    }
    void AlbumView(int k)
    {
        group=k; chosen=-1;
        Browse(Names[k]);
        if(k<7)
        {
            foreach(int id in Enumerable.Range(k*25,25)) PictureCard(id,Keep(PuzzlePictures.Preview(id)));
        }
        else
        {
            Card(null,"Добавить фото","Выбрать файл",Import);
            if(Directory.Exists(Album))
                foreach(string file in Directory.EnumerateFiles(Album,"*.png").OrderDescending())
                    if(int.TryParse(Path.GetFileNameWithoutExtension(file),out int id) && id>=175)
                    {
                        using var stream=File.OpenRead(file);
                        PictureCard(id,Keep(Bitmap.DecodeToWidth(stream,240)));
                    }
        }
        ResizeCards();
    }
    void PictureCard(int id,IImage art)
    {
        bool locked=!G.Available(id);
        Card(art,"Картина "+(id<175 ? id%25+1 : id-174),locked ? "◆ 3 000" : "",()=>{
            if(!locked) Difficulties(id);
            else Ask("Открыть картинку?", "Соберите каждую открытую картинку этой коллекции на сложности 2 или выше, чтобы открыть следующую. Эту картинку можно открыть сразу за 3000 ◆.",
                G.Gems>=3000 ? "Открыть за 3000 ◆" : "Недостаточно алмазов",()=>{if(G.Unlock(id) && Commit()) AlbumView(group);},true,art,G.Gems>=3000);
        },locked,badges:locked ? -1 : G.Stars(id));
    }
    void Difficulties(int id)
    {
        chosen=id; Browse("Выберите сложность");
        picture=Load(id);
        foreach(int d in Enumerable.Range(0,6))
            Card(picture,$"{d+1}. {Ranks[d]}"+((G.Stars(id)&(1<<d))!=0 ? "  ★" : ""),
                $"{PuzzleGame.CountAt(d)} деталей   ·   ◆ {PuzzleGame.Prizes[d]}",()=>{
                    if(!G.Begin(id,d)) { BuyLife(null,null); return; }
                    if(Commit()) Play();
                },rank:d);
        ResizeCards();
    }
    void Play()
    {
        Gallery.Children.Clear();
        Previous.IsVisible=Scroll.IsVisible=false;
        Board.IsVisible=Actions.IsVisible=true;
        Board.Set(G,picture!);
        Update();

    }
    async void Import()
    {
        if(host==null) return;
        try
        {
            var files=await host.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{
                Title="Картинка для пазла",FileTypeFilter=[FilePickerFileTypes.ImageAll]});
            if(files.Count==0 || host==null) return;
            using var file=files[0];
            await using var stream=await file.OpenReadAsync();
            using var copy=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),
                FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,81920,FileOptions.DeleteOnClose);
            await stream.CopyToAsync(copy);
            if(host==null || group!=7 || chosen>=0) return;
            copy.Position=0;
            using var probe=Bitmap.DecodeToWidth(copy,96);
            copy.Position=0;
            using var decoded=Bitmap.DecodeToWidth(copy,Math.Max(1,(int)(2560*Math.Min(1,probe.Size.AspectRatio))),BitmapInterpolationMode.HighQuality);
            Directory.CreateDirectory(Album);
            int id=175;
            while(File.Exists(FileFor(id))) id++;
            decoded.Save(FileFor(id)+".tmp",new PngBitmapEncoderOptions());
            File.Move(FileFor(id)+".tmp",FileFor(id));
            AlbumView(7);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException)
        { Confetti.ShowNotice("Не удалось открыть картинку. Попробуйте JPG или PNG."); }
    }
    void Ask(string title,string message,string? button=null,Action? action=null,bool dismiss=true,IImage? photo=null,bool enabled=true)
    {
        Heading.Text=title; Description.Text=message;
        Description.IsVisible=message.Length>0;
        Cancel.IsVisible=dismiss;
        Accept.IsVisible=button!=null; Accept.Content=button; Accept.IsEnabled=enabled;
        ParentPanel.Content=photo==null ? null : new Image{Source=photo,Stretch=Stretch.Uniform,Height=Math.Max(100,Bounds.Height-160)};
        ParentPanel.IsVisible=photo!=null;
        accept=action;
        Surface.IsEnabled=false; Shade.IsVisible=true; DialogScroll.Offset=default;
    }
    void Celebrate(Image photo)
    {
        var scale=new ScaleTransform();
        photo.RenderTransform=scale;
        photo.RenderTransformOrigin=RelativePoint.Center;
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        var pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        pulse.Tick+=(_,_)=>{
            double t=Math.Min(1,elapsed.Elapsed.TotalSeconds/1.1);
            double value=1-.34*Math.Pow(1-t,3)*Math.Cos(t*3*Math.PI);
            scale.ScaleX=scale.ScaleY=value;
            photo.Opacity=Math.Min(1,.35+t*3);
            if(t>=1 || ParentPanel.Content!=photo || host==null) pulse.Stop();
        };
        pulse.Start();
    }
    void Close(object? sender,RoutedEventArgs? e)
    {
        if(missing) { Menu(); return; }
        accept=null; Shade.IsVisible=false; Surface.IsEnabled=true; ParentPanel.Content=null;
    }
    void Confirm(object? sender,RoutedEventArgs e)
    {
        var run=accept; missing=false; Close(sender,e); run?.Invoke();
    }
    void Finish(object? sender,RoutedEventArgs e)=>Ask("Завершить партию?","Собранные детали этой партии будут потеряны. Потраченная попытка не возвращается.","Завершить",()=>{G.End(); if(Commit()) AlbumView(group);});
    void Preview(object? sender,RoutedEventArgs e)=>Ask("Образец","",photo:picture);
    void Fit(object? sender,RoutedEventArgs e)=>Board.Fit();
    void Larger(object? sender,RoutedEventArgs e)=>Board.Zoom(1.35);
    void Smaller(object? sender,RoutedEventArgs e)=>Board.Zoom(1/1.35);
    void Help(object? sender,RoutedEventArgs e)=>Ask("Как собрать пазл","Поднесите соседние детали друг к другу. Соединённые части двигаются вместе. Тяните за пустое место для прокрутки. Меняйте масштаб лупами, колёсиком мыши или двумя пальцами.\n\nПеретащите деталь на бокс. В боксе тоже можно собирать картину. Перетащите деталь или группу на «Вернуть на поле». Нажатие вернёт всё содержимое. Крестик закроет бокс без переноса. Кнопка «Всё поле» покажет все детали.\n\nНачало игры стоит одну попытку. Выход в меню сохраняет партию. Соберите все открытые картинки на сложности 2 или выше, чтобы открыть следующую.");
    void BuyLife(object? sender,RoutedEventArgs? e)
    {
        G.Recover(); Update();
        Ask("Попытки","Одна попытка за два часа. Максимум 5.",G.Attempts==5 ? "Запас полон" : G.Gems<2000 ? "Недостаточно алмазов" : "Купить за 2000 ◆",
            ()=>{if(G.BuyAttempt()) Commit();},enabled:G.Attempts<5 && G.Gems>=2000);
    }
    void ToggleSound(object? sender,RoutedEventArgs e) { G.Sound=!G.Sound; Commit(); }
    void Trade(object? sender,RoutedEventArgs e)=>Ask("Обмен особого алмаза","Добавить 100 ◆ в «Пазлы»?","1 ◈  →  100 ◆",()=>{if(G.Exchange()) Commit();},enabled:save.Profile.Stars>0);
    void ParentRefill(object? sender,RoutedEventArgs e)
    {
        Ask("Пополнение","");
        ParentPanel.IsVisible=true;
        ParentPanel.Content=new ParentForm(save,ApplicationPage.Puzzle,result=>{
            Close(null,null);
            if(result==null) Confetti.ShowNotice("Неверный пароль");
            else if(Commit()) Confetti.ShowNotice(result=="" ? "Пароль сохранён" : result);
        });
    }
}
