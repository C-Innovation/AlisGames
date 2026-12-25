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

    [System.Runtime.InteropServices.DllImport("winmm.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int mciSendString(string command, IntPtr result, int length, IntPtr window);

    private static int voice;
    private static bool PlayVoice(string path)
    {
        // Independent wave devices keep simultaneous streams and reward sounds separate.
        string alias = "alisfx" + (voice++ % 8);
        static int Send(string command) => mciSendString(command, IntPtr.Zero, 0, IntPtr.Zero);
        Send($"close {alias}");
        return Send($"open \"{path}\" type waveaudio alias {alias}") == 0 &&
               Send($"play {alias} from 0") == 0;
    }

    [STAThread]
    public static void Main(string[] args)
    {
        if (OperatingSystem.IsWindows())
        {
            var paths = new System.Collections.Generic.Dictionary<string,string>();
            // Serialize MCI opens off the rendering thread. Each voice has its own tail.
            var queue=new System.Collections.Concurrent.BlockingCollection<string>(8);
            GameAudio.Play=name=>queue.TryAdd(name);
            var player=new System.Threading.Thread(()=>
            {
                foreach(string name in queue.GetConsumingEnumerable())
                {
                    try
                    {
                        if (!paths.TryGetValue(name, out var path)) paths[name] = path = GameAudio.FileFor(name);
                        if (PlayVoice(path)) continue;
                        PlaySound(path, IntPtr.Zero, 0x20003);
                    }
                    catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
                }
            }) { IsBackground=true, Name="AlisGames audio" };
            player.Start();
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
