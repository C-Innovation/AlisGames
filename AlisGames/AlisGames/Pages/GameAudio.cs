using System;
using System.IO;
using Avalonia.Platform;

namespace AlisGames;

public static class GameAudio
{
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
