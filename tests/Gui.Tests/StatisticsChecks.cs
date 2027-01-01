using Newtonsoft.Json;
using ProtoBuf;
using SeraphAchievements;
using Vintagestory.API.MathTools;

internal static class StatisticsChecks
{
    public static void Run(Action<bool, string> check, string[] args)
    {
        var totals = JsonConvert.DeserializeObject<LifetimeStats>(
            """{"Values":[3598,12,2,3,4,5,6,7,8,9,10,11,12,13,14]}""")!;
        check(!totals.AddSurvivalSeconds(1) && totals.Values[0] == 3599, "seconds accumulate without a display update");
        check(totals.AddSurvivalSeconds(1) && totals.Values[0] == 3600, "minute rollover updates the display");
        check(totals.Values[1] == 12 && totals.Values[14] == 14 && totals.Extra.Count == 0, "old statistics load unchanged");

        var rules = StatRule.All;
        check(StatRule.ById.Count == rules.Length, "unique statistic keys");
        var vanilla = new StatTracker(rules.Where(r => r.Enabled(_ => false, _ => false, true)));
        check(vanilla.Keys.Length == 56 && rules.Length == 116, "base game and mod detail counts");
        check(StatRule.ById["timber"].Matches("vsslssmod:timberline-crosscut-east") &&
            !StatRule.ById["timber"].Matches("vsslssmod:timberframe-crosscut"), "count placed timber frames");
        check(StatRule.ById["logging"].Matches("loggingmod:trunksling-empty-east"), "trunk slings are logging stations");
        check(StatRule.ById["gears"].Matches("game:angledgears-n") && StatRule.ById["gears"].Matches("game:largegear3"),
            "wooden gears are available in 1.22.8");
        check(!StatRule.ById["drifters"].Enabled(_ => true, _ => true, false), "lore disabled");
        check(vanilla.Record(totals, "break", "game:ore-rich-nativecopper-granite") &&
            totals.Extra["ore"] == 1 && totals.Extra["copper"] == 1, "ore total and copper detail");
        check(!vanilla.Record(totals, "break", "other:ore-rich-nativecopper-granite"), "exact asset domain");
        check(!vanilla.Record(totals, "use", "game:barrelcactus-normal"), "exact barrel code");
        check(!vanilla.Record(totals, "place", "foodshelves:eggbasket"), "uninstalled content ignored");

        string[] blocks = ["game:anvil-copper", "foodshelves:eggbasket", "stonequarry:plugandfeather-iron"];
        string[] entities = ["game:tameddeer-elk-male-adult", "game:tamedhorse-light-adult-male"];
        var available = StatRule.Registered(blocks, entities);
        var enabled = new StatTracker(available.Where(r => r.Enabled(
            id => id is "stonequarryrepckfipil" or "carryon", id => id == "buildwright", true)));
        check(enabled.Keys.Contains("horse") && !enabled.Keys.Contains("camel"), "hide unavailable version-specific entities");
        check(!enabled.Keys.Contains("food") && enabled.Keys.Contains("blueprints"), "server and client gates are independent");
        check(enabled.Record(totals, "place", blocks[2]) && !enabled.Record(totals, "use", blocks[2]), "mod ID can differ from domain");
        check(enabled.Record(totals, "ride", entities[0]) && totals.Extra["elk"] == 1, "elk ride");
        check(enabled.Record(totals, "client", "blueprint") && !enabled.Record(totals, "client", "carry"), "client events are scoped");
        foreach (bool carrying in new[] { true, true, false, true, true, false, true })
            enabled.Observe(totals, true, carrying, true, true);
        enabled.Observe(totals, false, false, false, false);
        enabled.Observe(totals, true, true, false, false);
        check(totals.Extra["carry"] == 2 && !totals.Extra.ContainsKey("crawl"), "count transitions only in active survival sessions");
        var saved = JsonConvert.DeserializeObject<LifetimeStats>(JsonConvert.SerializeObject(totals))!;
        check(!vanilla.Keys.Contains("quarry") && saved.Extra["quarry"] == 1, "hidden counters survive save and reload");
        saved.Extra["ore"] = int.MaxValue;
        check(!saved.Increment("ore") && saved.Extra["ore"] == int.MaxValue, "counters saturate");
        var packet = Serializer.DeepClone(new Snapshot
        {
            Initial = true, StatKeys = enabled.Keys, Stats = saved.SnapshotValues(enabled.Keys)
        });
        check(packet.Stats.Length == LifetimeStats.BaseCount + packet.StatKeys.Length &&
            packet.Stats[LifetimeStats.BaseCount + Array.IndexOf(packet.StatKeys, "carry")] == 2, "stat keys and values round trip");
        var aim = Serializer.DeepClone(new Activity { Kind = "aim", Target = 42, Position = new BlockPos(31, 122, 65, 2) });
        check(aim.Kind == "aim" && aim.Target == 42 && aim.Position is { X: 31, Y: 122, Z: 65, dimension: 2 },
            "block selection preserves target, coordinates and dimension");

        foreach (string directory in args.Where(Directory.Exists))
        {
            var registered = StatRule.Registered(File.ReadLines(Path.Combine(directory, "blocks.txt")),
                File.ReadLines(Path.Combine(directory, "entities.txt")));
            var mods = File.ReadLines(Path.Combine(directory, "enabled.txt")).ToHashSet();
            var missing = rules.Except(registered).Where(r => r.Mod != "" && mods.Contains(r.Mod)).ToArray();
            check(missing.Length == 0, $"Missing registered codes in {directory}: {string.Join(", ", missing.Select(r => r.Id))}");
            Console.WriteLine($"{directory} matched {registered.Count(r => r.Mod == "")} base game detail rules");
        }
    }
}
