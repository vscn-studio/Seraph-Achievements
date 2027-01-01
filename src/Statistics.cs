using System.IO.Enumeration;

namespace SeraphAchievements;

// Keys are also used in the persistent Extra dictionary. Display order can change independently.
internal sealed record StatRule(string Id, string Action, string Target, string Mod = "")
{
    private readonly string[] patterns = Target.Split(',');
    public bool Matches(string code)
    {
        foreach (string pattern in patterns)
            if (FileSystemName.MatchesSimpleExpression(pattern, code, false)) return true;
        return false;
    }
    public string Group => Mod != "" ? "mods" : Action == "death" ? "kill" : Action;

    public bool Enabled(Func<string, bool> server, Func<string, bool> client, bool lore) => Mod switch
    {
        "" => lore || Id is not ("drifters" or "bowtorn" or "shivers" or "locusts"),
        _ when Mod[0] == '@' => client(Mod[1..]),
        _ => server(Mod)
    };

    public static readonly StatRule[] All =
    [
        new("ore", "break", "game:ore-*"),
        new("copper", "break", "game:ore-*-nativecopper-*"),
        new("iron", "break", "game:ore-*-hematite-*,game:ore-*-magnetite-*,game:ore-*-limonite-*"),
        new("rock", "break", "game:rock-*"),
        new("clay", "break", "game:rawclay-*"),
        new("peat", "break", "game:peat-*"),
        new("soil", "break", "game:soil-*"),
        new("sand", "break", "game:sand-*"),
        new("gravel", "break", "game:gravel-*"),
        new("bones", "break", "game:bonysoil*"),
        new("logs", "break", "game:log-grown-*,game:log-resin-*"),
        new("crops", "break", "game:crop-*"),

        new("torches", "place", "game:torch-*"),
        new("lanterns", "place", "game:lantern-*"),
        new("saplings", "place", "game:sapling-*"),
        new("planks", "place", "game:planks-*"),
        new("masonry", "place", "game:cobblestone-*,game:stonebricks-*"),
        new("fences", "place", "game:woodenfence-*"),
        new("ladders", "place", "game:ladder-*"),
        new("chests", "place", "game:chest-*,game:labeledchest-*,game:trunk-*"),
        new("vessels", "place", "game:storagevessel-*"),
        new("skeps", "place", "game:skep-*"),
        new("anvils", "place", "game:anvil-*"),
        new("axles", "place", "game:woodenaxle-*,game:metalaxle-*"),
        new("rotors", "place", "game:windmillrotor-*"),
        new("wheels", "place", "game:waterwheel-*"),
        new("gears", "place", "game:angledgears-*,game:spurgear-*,game:largegear3,game:metalspurgear*,game:hybridspurgear*,game:hybridcrowngear*,game:metalbevelgear*,game:metalangledgearmulti*"),

        new("fires", "use", "game:firepit*"),
        new("querns", "use", "game:quern-*"),
        new("ovens", "use", "game:clayoven-*"),
        new("barrels", "use", "game:barrel"),
        new("presses", "use", "game:fruitpress-*,game:fruitpresstop-*"),
        new("forges", "use", "game:forge"),
        new("smithing", "use", "game:anvil-*"),
        new("beds", "use", "game:bed-*"),
        new("chestuse", "use", "game:chest-*,game:labeledchest-*,game:trunk-*"),

        new("wolves", "kill", "game:wolf-*"),
        new("bears", "kill", "game:bear-*"),
        new("cats", "kill", "game:cat-*"),
        new("boars", "kill", "game:pig-*"),
        new("hares", "kill", "game:hare-*"),
        new("deer", "kill", "game:deer-*"),
        new("fish", "kill", "game:fish-*"),
        new("drifters", "kill", "game:drifter-*"),
        new("bowtorn", "kill", "game:bowtorn-*"),
        new("shivers", "kill", "game:shiver-*"),
        new("locusts", "kill", "game:locust-*"),

        new("fall", "death", "Fall"),
        new("drown", "death", "Drown"),

        new("rafts", "ride", "game:boat-raft-*"),
        new("boats", "ride", "game:boat-sailed-*"),
        new("elk", "ride", "game:tameddeer-*elk-*,game:semitameddeer-*elk-*"),
        new("horse", "ride", "game:tamedhorse-*"),
        new("camel", "ride", "game:tamedcamel-*"),
        new("moose", "ride", "game:tameddeer-moose-*"),

        new("handbook", "client", "read"),

        new("tracks", "place", "yangtransport:wagonrails-*,yangtransport:widerails_straight-*,yangtransport:widerails_turn_*,yangtransport:widerails_slope_*,yangtransport:widerails_swerve-*,yangtransport:widerails_fork-*", "yangtransport"),
        new("signals", "place", "yangtransport:*rails_signal-*,yangtransport:*rails_chain-*,yangtransport:*rails_oneway-*", "yangtransport"),
        new("stations", "place", "yangtransport:*rails_station-*", "yangtransport"),
        new("engines", "ride", "yangtransport:sglocomotive-*,yangtransport:enginecart-*", "yangtransport"),
        new("passenger", "ride", "yangtransport:sgwagon_passenger*,yangtransport:sgwagon_early_passenger*", "yangtransport"),
        new("junctions", "place", "yttextendedrails:widerails_*", "yttextendedrails"),
        new("ships", "ride", "shipwright:boat-*", "shipwright"),
        new("ferus", "ride", "equusferus:horse*", "equusferus"),
        new("carts", "ride", "cartwrightscaravan:cart*,cartwrightscaravan:sled*", "cartwrightscaravan"),
        new("ropes", "place", "ziplines:climbingrope*,ziplines:ropebridge*,ziplines:piton*", "ziplines"),
        new("carry", "state", "carry", "carryon"),
        new("crawl", "state", "crawl", "crawlanddive"),
        new("downed", "state", "downed", "downed"),
        new("flocks", "kill", "flocks:*", "flocks"),
        new("wells", "place", "vsslssmod:wellhead*,vsslssmod:wellwall*", "vsslssmod"),
        new("filters", "use", "vsslssmod:filterpot*,vsslssmod:watertreatment*", "vsslssmod"),
        new("bath", "use", "vsslssmod:bathtub*,vsslssmod:copperbathtub*", "vsslssmod"),
        new("noria", "place", "chinesefarming:noria*", "chinesefarming"),
        new("screw", "place", "archimedes_screw:water-archimedesscrew*", "thetruearchimedesscrew"),
        new("salt", "place", "fieldsofsalt:channel*,fieldsofsalt:source*,fieldsofsalt:pondmain*", "fieldsofsalt"),
        new("flowers", "place", "flowerbeds:flowerbed*", "flowerbeds"),
        new("substrate", "place", "wildfarmingfork:mushroomsubstrate*", "wildfarmingfork"),
        new("baskets", "place", "primitivesurvival:fishbasket*,primitivesurvival:weirtrap*", "primitivesurvival"),
        new("butcher", "use", "butchering:butchertable*,butchering:butcherhook*", "butchering"),
        new("food", "place", "foodshelves:*", "foodshelves"),
        new("stoneoven", "use", "stonebakeoven:oven*", "stonebakeoven"),
        new("rustic", "place", "rusticcookery:smoke*,rusticcookery:roastingdish*", "rusticcookery"),
        new("brewing", "use", "herbalinfusions:fermentingvat*,herbalinfusions:keg*,herbalinfusions:infusionvessel*", "herbalinfusions"),
        new("herbal", "use", "herbalmedicinals:apothecarybench*,herbalmedicinals:mortar*", "herbalmedicinals"),
        new("incense", "place", "herbalsmokeables:*censer*,herbalsmokeables:incense*", "herbalsmokeables"),
        new("quarry", "place", "stonequarry:plugandfeather*", "stonequarryrepckfipil"),
        new("tools", "use", "toolsmith:workbench*,toolsmith:grindstone*", "toolsmith"),
        new("pulley", "use", "watersheds:wellpulley-*", "watersheds"),
        new("guns", "use", "gunsofhistory:gunsmithbench*", "gunsofhistory"),
        new("pottery", "use", "potterwheelfork:potterswheel*", "potterwheelfork"),
        new("spinning", "use", "spinningwheel:hpspinningwheel*,spinningwheel:hpflyshuttleloom*", "spinningwheel"),
        new("hides", "use", "hideracks:rack-*", "hideracks"),
        new("wood", "use", "immersivewoodworking:sawhorse*,immersivewoodworking:choppingblock*", "immersivewoodworking"),
        new("logging", "use", "loggingmod:sawhorse*,loggingmod:trunksling-*,loggingmod:splittinglog-*,loggingmod:advancedsplittinglog-*", "loggingmod"),
        new("timber", "place", "vsslssmod:timberline-*", "vsslssmod"),
        new("pumps", "use", "vsslssmod:pumpbase", "vsslssmod"),
        new("modularbeds", "use", "modularbeds:*bed-*,modularbeds:featherroll-*,modularbeds:springroll-*,modularbeds:doublemattress-*", "modularbeds"),
        new("surface", "use", "rkncrafting:craftingsurface*", "rkncrafting"),
        new("scaffolds", "place", "scaffolding:scaffolding*", "scaffolding"),
        new("roof", "place", "vsroofing:roof*", "vsroofing"),
        new("gates", "place", "portcullis:portcullis*,portcullis:drawbridge*", "portcullis"),
        new("tiles", "place", "bricklayers:claytile*,bricklayers:clayshingle*", "bricklayers"),
        new("glazed", "place", "glazedpots:*", "glazedpots"),
        new("chiseled", "place", "chiseltools:chiseled*", "chiseltools"),
        new("furniture", "place", "kevinsfurniture:*", "kevinsfurniture"),
        new("comfy", "place", "comfybeds:bed-comfy*", "comfybeds"),
        new("storage", "place", "purposefulstorage:*", "purposefulstorage"),
        new("candles", "place", "candela:tallowcandle*", "candela"),
        new("shops", "place", "vinconomy:shop*,vinconomy:*stall*", "vinconomy"),
        new("canvas", "place", "vintagecanvas:*canvas*,vintagecanvas:*easel*", "vintagecanvas"),
        new("music", "place", "vsinstrumentsredux:phonograph*,vsinstrumentsredux:musicbox*", "vsinstrumentsredux"),
        new("instruments", "place", "vsinstrumentsredux:instrument_*", "vsinstrumentsreduxexpansionc"),
        new("maps", "place", "vsscsmod:mountedmap*,vsscsmod:groundmaps*", "vsscsmod"),
        new("blueprints", "client", "blueprint", "@buildwright"),
        new("tech", "client", "techtree", "vssttmod"),
    ];

    public static readonly Dictionary<string, StatRule> ById = All.ToDictionary(rule => rule.Id);

    // Resolve once per world, after mods have registered their blocks and entities.
    public static StatRule[] Registered(IEnumerable<string> blocks, IEnumerable<string> entities)
    {
        var blockCodes = blocks.ToLookup(Domain);
        var entityCodes = entities.ToLookup(Domain);
        return All.Where(rule => rule.Action switch
        {
            "place" or "break" or "use" => blockCodes[Domain(rule.Target)].Any(rule.Matches),
            "kill" or "ride" => entityCodes[Domain(rule.Target)].Any(rule.Matches),
            _ => true
        }).ToArray();

        static string Domain(string code)
        {
            int split = code.IndexOf(':');
            return split > 0 ? code[..split] : "";
        }
    }
}

internal sealed class StatTracker
{
    public readonly string[] Keys;
    private readonly ILookup<string, StatRule> rules;
    private readonly HashSet<string> states = [];
    private bool observed;

    public StatTracker(IEnumerable<StatRule> active)
    {
        var selected = active.ToArray();
        rules = selected.ToLookup(r => r.Action);
        Keys = selected.Select(r => r.Id).ToArray();
    }

    public bool Record(LifetimeStats totals, string action, string code)
    {
        bool changed = false;
        foreach (var rule in rules[action])
            if (rule.Matches(code)) changed |= totals.Increment(rule.Id);
        return changed;
    }

    // Establish a baseline on join and mode changes. A held state counts only on entry.
    public bool Observe(LifetimeStats totals, bool survival, bool carry, bool crawl, bool downed)
    {
        bool changed = false;
        foreach (var rule in rules["state"])
        {
            bool active = rule.Target switch { "carry" => carry, "crawl" => crawl, "downed" => downed, _ => false };
            if (!active) states.Remove(rule.Id);
            else if (states.Add(rule.Id) && observed && survival) changed |= totals.Increment(rule.Id);
        }
        observed = survival;
        return changed;
    }
}
