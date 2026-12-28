using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AlisGames.Core;

// The first record is active. Only the original player uses the pre-profile file.
public sealed class PlayerProfiles
{
    public sealed record Player(Guid Id,string Name);
    public const int MaxName=24;
    public static PlayerProfiles Local { get; }=new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AlisGames"));
    private readonly string folder, index;
    private Player[] players=[new(Guid.Empty,"Alisa")];
    public IReadOnlyList<Player> All=>players;
    public Player Active=>players[0];
    public string SavePath=>FileFor(Active);
    public bool ReadError {get;}
    private string FileFor(Player player)=>Path.Combine(folder,
        player.Id==Guid.Empty ? "magic-v1.bin" : $"player-{player.Id:N}.bin");

    public PlayerProfiles(string directory)
    {
        folder=directory;
        index=Path.Combine(folder,"players.txt");
        try
        {
            var list=new List<Player>();
            foreach(string row in File.ReadAllLines(index))
            {
                if(row.Length<34 || row[32]!='\t' || !Guid.TryParseExact(row[..32],"N",out var id)
                    || !Valid(row[33..]) || list.Any(p=>p.Id==id || Same(p.Name,row[33..])))
                    throw new InvalidDataException();
                list.Add(new(id,row[33..]));
            }
            if(list.Count==0) throw new InvalidDataException();
            players=list.ToArray();
        }
        catch(FileNotFoundException) { }
        catch(DirectoryNotFoundException) { }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Never overwrite an unreadable catalogue or attribute another player's moves to Alisa.
            ReadError=true;
        }
    }

    private static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    private static bool Valid(string name)=>name.Length is >0 and <=MaxName && name.Trim()==name &&
        !name.Any(c=>char.IsControl(c) || c is '\u2028' or '\u2029');

    private void Commit(Player[] next)
    {
        if(ReadError) throw new InvalidDataException();
        Directory.CreateDirectory(folder);
        File.WriteAllLines(index+".tmp",next.Select(p=>$"{p.Id:N}\t{p.Name}"));
        File.Move(index+".tmp",index,true);
        players=next;
    }

    public void Create(string name)
    {
        name=name.Trim();
        if(!Valid(name)) throw new ArgumentException("Введите имя от 1 до 24 символов.");
        if(players.Any(p=>Same(p.Name,name))) throw new ArgumentException("Такой профиль уже есть.");
        Commit([new(Guid.NewGuid(),name),..players]);
    }

    public void Select(Player player)
    {
        if(!players.Contains(player)) throw new ArgumentException("Профиль не найден.");
        if(Active!=player) Commit([player,..players.Where(p=>p!=player)]);
    }

    public void Delete(Player player,string confirmation)
    {
        if(players.Length==1 || !players.Contains(player)) throw new ArgumentException("Нужен хотя бы один профиль.");
        if(!Same(confirmation.Trim(),player.Name)) throw new ArgumentException("Имя не совпадает.");
        var previous=players;
        Commit(players.Where(p=>p!=player).ToArray());
        try
        {
            string album=FileFor(player)+".pictures";
            if(Directory.Exists(album))
            {
                foreach(string file in Directory.EnumerateFiles(album,"*.png"))
                    if(int.TryParse(Path.GetFileNameWithoutExtension(file),out int id) && id>=175) File.Delete(file);
                if(!Directory.EnumerateFileSystemEntries(album).Any()) Directory.Delete(album);
            }
            File.Delete(FileFor(player));
        }
        catch(IOException) { Commit(previous); throw; }
        catch(UnauthorizedAccessException) { Commit(previous); throw; }
    }
}
