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
}

