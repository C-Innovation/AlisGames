using System;
using System.IO;

namespace AlisGames.Core;

public enum DailyGoal { Merge, Orders, Pairs, Victory }

public sealed class GameProfile
{
    private readonly TimeProvider clock;
    private readonly byte[] counts = new byte[4];
    private readonly long[] bestTimes = new long[3];
    private readonly int[] bestMoves = new int[3];
    private int day;
    public int Stars { get; private set; }
    public bool PairSound { get; set; } = true;
    public bool WorkshopStarted { get; set; }
    public int Earned
    {
        get
        {
            int total = 0;
            foreach (var goal in Enum.GetValues<DailyGoal>())
                if (Progress(goal) >= Target(goal)) total += Prize(goal);
            return total;
        }
    }

    public GameProfile(TimeProvider clock)
    {
        this.clock = clock;
        Refresh();
    }

    public bool Refresh()
    {
        int today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime).DayNumber;
        if (today <= day) return false;
        day = today;
        Array.Clear(counts);
        return true;
    }

    public int Target(DailyGoal goal)
    {
        Refresh();
        return goal switch
        {
            DailyGoal.Merge => 8 + day % 3 * 2,
            DailyGoal.Orders => 2 + day % 2,
            DailyGoal.Pairs => 6 + day % 3 * 2,
            DailyGoal.Victory => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(goal))
        };
    }
    public static int Prize(DailyGoal goal) => goal switch
    {
        DailyGoal.Merge => 1, DailyGoal.Orders => 3,
        DailyGoal.Pairs => 2, DailyGoal.Victory => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(goal))
    };
    public int Progress(DailyGoal goal)
    {
        Refresh();
        return counts[(int)goal];
    }
    internal void Advance(DailyGoal goal, int by = 1)
    {
        int limit = Target(goal);
        ref byte current = ref counts[(int)goal];
        if (current >= limit) return;
        current = (byte)Math.Min(limit,current+by);
        if (current == limit) Stars += Prize(goal);
    }
    internal bool Spend()
    {
        if (Stars <= 0) return false;
        Stars--;
        return true;
    }
    public long BestTime(int difficulty) => bestTimes[difficulty];
    public int BestMoves(int difficulty) => bestMoves[difficulty];

    internal void Record(int difficulty, int moves, long milliseconds)
    {
        if (difficulty > 0) Advance(DailyGoal.Victory);
        if (bestMoves[difficulty]==0 || moves < bestMoves[difficulty]) bestMoves[difficulty]=moves;
        if (bestTimes[difficulty]==0 || milliseconds < bestTimes[difficulty])
            bestTimes[difficulty]=Math.Max(1,milliseconds);
    }

    internal const int Size = 50;
    internal void Write(BinaryWriter w)
    {
        Refresh();
        w.Write(day);
        w.Write(Stars);
        w.Write(counts);
        w.Write(PairSound);
        w.Write(WorkshopStarted);
        for (int i=0;i<3;i++) { w.Write(bestTimes[i]); w.Write(bestMoves[i]); }
    }
    internal void Read(BinaryReader r)
    {
        day=r.ReadInt32();
        Stars=r.ReadInt32();
        r.BaseStream.ReadExactly(counts);
        PairSound=r.ReadBoolean();
        WorkshopStarted=r.ReadBoolean();
        for (int i=0;i<3;i++)
        {
            bestTimes[i]=r.ReadInt64();
            bestMoves[i]=r.ReadInt32();
            if (bestTimes[i]<0 || bestMoves[i]<0) throw new InvalidDataException();
        }
        if (Stars<0 || day<0 || day>DateOnly.MaxValue.DayNumber) throw new InvalidDataException();
        Refresh();
    }
}
