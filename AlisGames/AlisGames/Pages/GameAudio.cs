using System;
using System.IO;
using System.Linq;
using Avalonia.Platform;

namespace AlisGames;

public static class GameAudio
{
    public static string[] Keys => AssetLoader.GetAssets(new Uri("avares://AlisGames/Assets/Audio/"),null)
        .Where(uri=>uri.AbsolutePath.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))
        .Select(uri=>Path.GetFileNameWithoutExtension(uri.AbsolutePath)).ToArray();

    public static Action<string>? Play { get; set; }
    public static string FileFor(string name)
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlisGames", "Audio");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name + ".wav");
        using var input = AssetLoader.Open(new Uri($"avares://AlisGames/Assets/Audio/{name}.wav"));
        using var output = File.Create(path);
        input.CopyTo(output);
        return path;
    }
}
