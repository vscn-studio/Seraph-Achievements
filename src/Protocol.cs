using ProtoBuf;

namespace SeraphAchievements;

[ProtoContract]
public sealed class Activity
{
    [ProtoMember(1)] public string Kind { get; set; } = "";
    [ProtoMember(2)] public string[] Mods { get; set; } = [];
    [ProtoMember(3)] public int[] Enabled { get; set; } = [];
    [ProtoMember(4)] public long Target { get; set; }
}

[ProtoContract]
public sealed class Snapshot
{
    [ProtoMember(1)] public bool Initial { get; set; }
    // Pairs of catalog index and progress. Omitted nodes are hidden on initial sync.
    [ProtoMember(2)] public int[] Values { get; set; } = [];
}

