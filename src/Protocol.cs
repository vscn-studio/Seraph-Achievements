using ProtoBuf;

namespace SeraphAchievements;

[ProtoContract]
public sealed class Activity
{
    [ProtoMember(1)] public string Kind { get; set; } = "";
    [ProtoMember(2)] public string[] Mods { get; set; } = [];
    // Field 3 formerly held redundant catalog indices. The server selects active rules.
    [ProtoMember(4)] public long Target { get; set; }
}

[ProtoContract]
public sealed class Snapshot
{
    [ProtoMember(1)] public bool Initial { get; set; }
    // Pairs of catalog index and progress. Omitted nodes are hidden on initial sync.
    [ProtoMember(2)] public int[] Values { get; set; } = [];
    // Only fresh unlocks, including ones earned during the initial inventory scan.
    [ProtoMember(3)] public int[] Awards { get; set; } = [];
    [ProtoMember(4)] public int[] Stats { get; set; } = [];
}

internal sealed class LifetimeStats
{
    public const int Count = 15;
    public int[] Values { get; set; } = new int[Count];
    public bool Add(int index, int amount = 1)
    {
        if (amount <= 0 || index < 0 || index >= Count) return false;
        int next = (int)Math.Min(int.MaxValue, (long)Values[index] + amount);
        if (next == Values[index]) return false;
        Values[index] = next;
        return true;
    }
    public bool Max(int index, int value)
    {
        if (index < 0 || index >= Count || value <= Values[index]) return false;
        Values[index] = value;
        return true;
    }
}

