using Avalonia;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using System;

namespace AlisGames.Desktop;

/// <summary>
/// Точка входа настольного приложения.
/// </summary>
internal sealed class Program
{
    /// <summary>
    /// До вызова <see cref="BuildAvaloniaApp"/> нельзя обращаться к Avalonia
    /// и к коду, которому нужен контекст синхронизации: он ещё не создан.
    /// </summary>
    [System.Runtime.InteropServices.DllImport("winmm.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool PlaySound(string file, IntPtr module, int flags);

    [STAThread]
    public static void Main(string[] args)
    {
        if (OperatingSystem.IsWindows())
        {
            var paths = new System.Collections.Generic.Dictionary<string,string>();
            GameAudio.Play = name =>
            {
                try
                {
                    if (!paths.TryGetValue(name, out var path)) paths[name] = path = GameAudio.FileFor(name);
                    PlaySound(path, IntPtr.Zero, 0x20003);
                }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
            };
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// Конфигурация Avalonia.
    /// <para>
    /// Имя метода менять нельзя. Конструктор предварительного просмотра
    /// разметки в Visual Studio и Rider ищет в точке входа открытый статический
    /// метод с именем <c>BuildAvaloniaApp</c>, возвращающий <see cref="AppBuilder"/>.
    /// При другом имени предпросмотр падает с
    /// <c>InvalidOperationException: Unable to create AppBuilder from type</c>.
    /// </para>
    /// </summary>
    public static AppBuilder BuildAvaloniaApp()
    {
        // Поставщик иконок регистрируется до запуска приложения:
        // стили кнопок обращаются к нему при первой отрисовке.
        IconProvider.Current.Register<FontAwesomeIconProvider>();

        return AppBuilder.Configure<App>()
                         .UsePlatformDetect()
                         .WithInterFont()
                         .LogToTrace();
    }
}
