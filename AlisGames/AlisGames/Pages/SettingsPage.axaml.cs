using System;
using System.IO;
using AlisGames.Core;
using AlisGames.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace AlisGames;

public partial class SettingsPage : BasePage<SettingsPageViewModel>
{
    private readonly PlayerProfiles profiles;
    private PlayerProfiles.Player? deleting;

    public SettingsPage() : this(null) { }
    public SettingsPage(SettingsPageViewModel? vm) : this(vm, PlayerProfiles.Local) { }
    public SettingsPage(SettingsPageViewModel? vm, PlayerProfiles players) : base(vm)
    {
        profiles=players;
        InitializeComponent();
        RefreshPlayers();
    }

    private void Message(string text)
    {
        ProfileMessage.Text=text;
        ProfileMessage.IsVisible=text.Length>0;
    }

    private void RefreshPlayers()
    {
        deleting=null;
        DeletePanel.IsVisible=false;
        CreatePanel.IsVisible=!profiles.ReadError;
        PlayerRows.IsEnabled=true;
        PlayerRows.Children.Clear();
        Message("");
        if(profiles.ReadError)
        {
            Message("Не удалось прочитать список профилей. Игры временно недоступны.");
            return;
        }
        foreach(var player in profiles.All)
        {
            bool active=player==profiles.Active;
            var row=new Grid { ColumnDefinitions=new("*,Auto"), ColumnSpacing=6 };
            var select=new Button {
                Content=new TextBlock { Text=(active ? "✓  " : "")+player.Name, TextWrapping=TextWrapping.Wrap },
                HorizontalAlignment=HorizontalAlignment.Stretch,
                HorizontalContentAlignment=HorizontalAlignment.Left,
                Background=Brush.Parse(active ? "#13786F" : "#514075")
            };
            select.Classes.Add("profile");
            select.Click+=(_,_)=>Change(()=>profiles.Select(player));
            row.Children.Add(select);
            if(profiles.All.Count>1)
            {
                var remove=new Button { Content="Удалить", Foreground=Brush.Parse("#FFD0DD") };
                remove.Classes.Add("profile");
                Grid.SetColumn(remove,1);
                remove.Click+=(_,_)=>{
                    deleting=player;
                    Confirmation.Text="";
                    DeletePrompt.Text=$"Все достижения и сохранения игрока «{player.Name}» будут удалены. Для подтверждения введите имя профиля.";
                    Message("");
                    PlayerRows.IsEnabled=false;
                    CreatePanel.IsVisible=false;
                    DeletePanel.IsVisible=true;
                    Avalonia.Threading.Dispatcher.UIThread.Post(()=>{
                        if(deleting!=player) return;
                        Confirmation.Focus();
                        DeletePanel.BringIntoView();
                    },Avalonia.Threading.DispatcherPriority.Loaded);
                };
                row.Children.Add(remove);
            }
            PlayerRows.Children.Add(row);
        }
    }

    private void Change(Action action)
    {
        try
        {
            action();
            NewName.Text="";
            RefreshPlayers();
            Message($"Активный профиль · {profiles.Active.Name}");
        }
        catch(ArgumentException ex) { Message(ex.Message); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Message("Не удалось сохранить изменения профиля.");
        }
    }

    private void AddPlayer(object? sender,RoutedEventArgs e)=>Change(()=>profiles.Create(NewName.Text??""));
    private void CancelDelete(object? sender,RoutedEventArgs e)=>RefreshPlayers();
    private void ConfirmDelete(object? sender,RoutedEventArgs e)
    {
        if(deleting is { } player) Change(()=>profiles.Delete(player,Confirmation.Text??""));
    }
}
