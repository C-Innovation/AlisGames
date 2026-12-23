using Android.App;
using Android.Media;
using AlisGames;
using Android.Content.PM;
using Avalonia.Android;

// Класс намеренно объявлен в глобальном пространстве имён.
// Внутри пространства имён вида AlisGames.Android имя Android в директивах
// using разрешалось бы неоднозначно (Android.App против AlisGames.Android).

/// <summary>
/// Активность-носитель приложения на Android.
/// <para>
/// В Avalonia 12 активность больше не параметризуется типом приложения и не
/// настраивает <c>AppBuilder</c> — этим занимается <see cref="MainApplication"/>.
/// Представление создаётся фабрикой
/// <c>IActivityApplicationLifetime.MainViewFactory</c> в <c>App</c>, поэтому
/// активность можно пересоздавать без повторной настройки Avalonia.
/// </para>
/// </summary>
[Activity(
    Label = "AlisGames",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@drawable/Icon",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
    private SoundPool? pool;
    protected override void OnCreate(Android.OS.Bundle? state)
    {
        base.OnCreate(state);
        Window?.AddFlags(Android.Views.WindowManagerFlags.KeepScreenOn);
        var attributes = new AudioAttributes.Builder()!.SetUsage(AudioUsageKind.Game)!
            .SetContentType(AudioContentType.Sonification)!.Build();
        pool = new SoundPool.Builder()!.SetMaxStreams(5)!.SetAudioAttributes(attributes)!.Build();
        if (pool == null) return;
        var sounds = new System.Collections.Generic.Dictionary<string,int>();
        foreach (string key in new[] { "spawn", "merge", "order", "pour1", "pour2", "pour3", "pour4",
            "crystalMatch","crystalCascade","crystalFlower","crystalStar","crystalPrism","crystalWin" })
        {
            try { sounds[key] = pool.Load(GameAudio.FileFor(key), 1); }
            catch (System.Exception ex) when (ex is System.IO.IOException or System.UnauthorizedAccessException) { }
        }
        GameAudio.Play = key =>
        {
            if (sounds.TryGetValue(key, out int id)) pool?.Play(id, 1, 1, 1, 0, 1);
        };
    }

    protected override void OnDestroy()
    {
        GameAudio.Play = null;
        pool?.Release();
        pool = null;
        base.OnDestroy();
    }
}
