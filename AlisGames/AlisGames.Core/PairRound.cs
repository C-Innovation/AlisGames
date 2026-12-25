using System;
using System.Linq;

namespace AlisGames.Core;

public sealed class PairRound
{
    private readonly GameProfile? profile;
    private readonly int difficulty;
    private readonly int[] items;
    private readonly bool[] matched;
    public int Columns { get; }
    public int Rows { get; }
    public int Count => items.Length;
    public int Found { get; private set; }
    public int Moves { get; private set; }
    public int First { get; private set; } = -1;
    public int Second { get; private set; } = -1;
    public bool Won => Found * 2 == Count;
    public bool Busy => Second >= 0;
    public int this[int i] => items[i];
    public bool Matched(int i) => matched[i];
    public bool Visible(int i) => matched[i] || First == i || Second == i;

    public PairRound(int difficulty, Random? rng = null, GameProfile? profile = null)
    {
        this.profile = profile;
        this.difficulty = difficulty;
        (Columns,Rows) = difficulty switch
        {
            0 => (3,4), 1 => (4,5), 2 => (6,6),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
        rng ??= Random.Shared;
        var pool = Enumerable.Range(1,81).Where(id => id!=Workshop.Joker && !Workshop.Source(id)).ToArray();
        rng.Shuffle(pool);
        items = pool.Take(Columns*Rows/2).SelectMany(id => new[]{id,id}).ToArray();
        rng.Shuffle(items);
        matched = new bool[Count];
    }

    public bool Turn(int i)
    {
        if (Busy || Visible(i)) return false;
        if (First < 0) First = i;
        else { Second = i; Moves++; }
        return true;
    }

    public void Resolve(long milliseconds = 0)
    {
        if (!Busy) return;
        if (items[First] == items[Second])
        {
            matched[First] = matched[Second] = true;
            Found++;
            profile?.Advance(DailyGoal.Pairs);
            if (Won) profile?.Record(difficulty,Moves,milliseconds);
        }
        First = Second = -1;
    }
}
