using SeraphAchievements;

var all = Catalog.All;
var map = all.ToDictionary(n => n.Id);
int checks = 0;
void Check(bool expected, string message)
{
    if (!expected) throw new Exception(message);
    checks++;
}
Check(all.Length == 294 && all.Select(n => n.Chapter).Distinct().Count() == 13, "catalog layout");
Check(all.All(n => n.Icon == n.Target && n.Action is "have" or "kinds" or "groups" or "place" or "break" or "use" or "stand" or "aim" ||
    n.Icon.Split(',').All(code => code.Contains(':'))), "icons use collectible objectives or explicit game/mod codes");
Check(all.GroupBy(n => (n.Chapter,n.Branch)).All(g => g.Count() == 3), "branches");
Check(all.Select(n => n.Title).Distinct().Count() == all.Length, "titles");
Check(all.Where(n => n.Gate is not ("" or "!lore")).Select(n => n.Mod).Distinct().Count() == 163, "pack");
Check(all.Count(n => n.Enabled(_ => false, _ => false, true)) == 59, "vanilla");
Check(!map["lore"].Enabled(_ => true,_ => true,false), "lore disabled");
Check(!map["betterhandbook"].Enabled(_ => true,_ => false,true), "client mods");
Check(map["betterhandbook"].Enabled(_ => false,_ => true,true), "client mod present");
Check(!map["cbr"].Enabled(_ => false,_ => true,true), "server mods");
Check(Catalog.ClientMods.IsSupersetOf(["buildwright", "yangcoifix", "sheydermod", "vscnlangpackupdater"]), "client pack gates");
Check(!map["buildwrightserver"].Enabled(_ => false, _ => true, true), "blueprint client does not enable server building goals");
Check(!map["buildwright"].Enabled(_ => true, _ => false, true), "blueprint server does not enable client dialog");
Check(!map["yttenhancedinteractionfiltering"].Enabled(id => id != "yangtransport", _ => true, true), "interaction patch alone has no trains");
Check(!map["cartcargo"].Enabled(id => id != "cartwrightscaravan", _ => true, true), "cargo requires carts");
Check(!map["cartcarryonpatch"].Enabled(id => id != "carryon", _ => true, true), "carrying requires Carry On");
Check(!map["polishedtiles"].Enabled(id => id == "vscngroundworks", _ => true, true) &&
    map["vscngroundworks"].Enabled(id => id == "vscngroundworks", _ => true, true), "only tile work needs Bricklayers");
Check(!map["attributerenderinglibrary"].Enabled(id => id != "modularbeds", _ => true, true), "bedding needs Modular Beds");
Check(all.Count(n => !n.Enabled(_ => true, _ => true, true, timber: false)) == 9, "hide timber goals with older SLSS");
foreach (string id in new[] { "clothingzfightfix", "vsslssmoddebug" })
    Check(map[id].Enabled(_ => false, mod => mod == id, true) && !map[id].Enabled(_ => true, _ => false, true), id);
Check(map["cookui"].Enabled(_ => false, id => id == "cookui", true) &&
    !map["cookui"].Enabled(_ => true, _ => false, true), "Cook UI is client-only");
Check(AchievementSearch.Matches(map["flint"], "金石", "原版游戏"), "search title");
Check(AchievementSearch.Matches(map["flint"], "燧石", "原版游戏"), "search condition");
Check(AchievementSearch.Matches(map["flint"], "原版 石上", "原版游戏"), "search chapter and source");
Check(AchievementSearch.Matches(map["betterhandbook"], "BETTERHandbook", "Better Handbook"), "search case insensitive mod id");
Check(AchievementSearch.Matches(map["betterhandbook"], "更好的手册", "更好的手册"), "search translated mod name");
Check(AchievementSearch.Matches(map["flint"], "  \t\n", "原版游戏"), "empty search");
Check(!AchievementSearch.Matches(map["flint"], "点石 不存在", "原版游戏"), "search all terms");
Check(!AchievementSearch.Matches(map["flint"], "不存在的成就", "原版游戏"), "search no match");
var vanilla = all.Where(n => n.Enabled(_ => false, _ => false, true)).ToArray();
Check(!vanilla.Any(n => AchievementSearch.Matches(n, "betterhandbook", "原版游戏")), "search cannot reveal absent mods");
foreach (var n in all)
{
    Check(AchievementSearch.Matches(n, n.Title, n.Mod), "search every title " + n.Id);
    if (n.Gate is not ("" or "!lore"))
        Check(!n.Enabled(_ => false, _ => false, true), "missing mod hidden " + n.Id);
}
Check(!map["knife"].Matches("other:knife-generic-flint"), "domains");
Check(map["knife"].Matches("game:knifeblade-flint"), "flint blade");
var b = new Progress(new Journal(), all);
void Expect(string id,int value) => Check(b.Value(map[id]) == value,id);
b.Inventory(new(){["game:stick"]=15,["game:seeds-rye"]=20,["other:stick"]=1});
Expect("stick",15);
Expect("seeds",1);
b.Inventory(new(){["game:seeds-rye"]=2,["game:seeds-rice"]=2,["game:seeds-flax"]=1,["game:seeds-spelt"]=7,
    ["game:bandage"]=2,["game:poultice-honey"]=2});
Expect("seeds",4);
Expect("stick",0);
Expect("seraphstatushud",4);
b.Inventory([]);
Expect("seeds",4);
for (int i = 0; i < 3; i++) b.Event("place","game:torch-basic-lit-up");
Expect("torch",3);
Expect("clickuptorches",0);
b.Event("kill","game:wolf-european-adult");
Expect("wolf",1);
b.Signal("walk",501);
Expect("footprints",500);
Expect("komet",501);
Expect("realisticrapids",0);
b.Signal("range",10);
b.Signal("range",9);
Expect("terraprety",10);
b.Event("client","read");
Expect("pinyinsearch",1);
Expect("betterhandbook",0);
Expect("complete",0);
b = new(Journal.Read(b.Data.Save()),all);
Expect("wolf",1);
Expect("torch",3);
b.Event("kill","game:wolf-european-adult");
Check(b.Awards.Count == 0,"replay");
for (int i=0;i<5;i++) b.Event("place","game:torch-basic-lit-up");
Check(b.Awards.Single().Id == "torch", "duplicate award");
b = new(new Journal(),all.Where(n => n.Enabled(_ => false,_ => false,false)));
b.Signal("swim",1000);
Check(b.Changed.Count == 0,"inactive rules");
foreach (var n in b.Active.Where(n => n.Target is not ("total" or "complete"))) b.Data.Done.Add(n.Id);
b.Milestones();
Check(b.Awards.Count == 3 && b.Awards.Last().Id == "complete", "active milestones");
b.Milestones();
Check(b.Awards.Count == 3, "idempotent");

// Use registered codes from the first test pack. Straight track stacks can span gauges.
b = new(new Journal(), all);
b.Inventory(new() { ["yangtransport:wagonrails-straight-ne-wood"] = 7,
    ["yangtransport:widerails_straight-ns-metal"] = 8, ["yangtransport:widerails_station-ne-metal"] = 1,
    ["yttextendedrails:widerails_pcrossing_compact-wood"] = 1, ["game:jug-blue-raw"] = 1 });
Expect("yangtransport", 15);
Expect("railstation", 1);
Expect("yttextendedrails", 1);
Expect("railsignal", 0);
Expect("yangcoifix", 0);
b.Inventory(new() { ["yangtransport:widerails_straight-ns-wood"] = 16, ["game:jug-blue-fired"] = 1 });
Expect("yangtransport", 16);
Expect("yangcoifix", 1);
foreach (var (id, code) in new (string, string)[] {
    ("railbend", "widerails_swerve-ne-metal"), ("railengine", "steamengine-simple-north"),
    ("railcart", "enginecart-standard"), ("raillocomotive", "sglocomotive-advanced"),
    ("railsignal", "wagonrails_chain-ne-wood"), ("railwagon", "sgwagon_fridge"),
    ("railtools", "nerdtool-iron"), ("conductor", "conductorlocust")
})
    Check(Catalog.InventoryMatches("yangtransport:" + code).Single().Id == id, code);
b.Event("place", "game:door-solid-oak");
Expect("collisionflowfields", 0);
b.Event("place", "game:door-2x3gate-oak");
Expect("collisionflowfields", 1);
b.Event("client", "companion");
Expect("carried", 0);
b.Signal("companion");
Expect("carried", 1);
b.Event("look", "yangtransport:sglocomotive-standard");
Expect("yttenhancedinteractionfiltering", 1);
Expect("raildriver", 0);
b.Event("ride", "yangtransport:sgwagon_early_passenger");
Expect("railpassenger", 1);
Expect("raildriver", 0);
b.Event("ride", "yangtransport:sglocomotive-primitive");
Expect("raildriver", 1);
b = new(Journal.Read(b.Data.Save()), all.Where(n => n.Enabled(id => id == "vssttmod", id => id == "buildwright", true)));
b.Event("client", "blueprint");
b.Event("client", "techtree");
b.Event("client", "modmanager");
Expect("buildwright", 1);
Expect("vssttmod", 1);
Expect("integratedmodmanager", 0);
Check(b.Data.Done.Contains("yangtransport") && !b.Active.Contains(map["yangtransport"]), "hidden pack progress retained");

// Real pack codes: categories ignore material and size, while kinds count distinct collectibles.
b = new(new Journal(), all);
b.Inventory(new() { ["game:axe-copper"] = 1, ["game:axe-iron"] = 1, ["game:axe-steel"] = 1,
    ["game:axe-flint"] = 1, ["game:axe-gold"] = 1, ["cataclysm:meteorfragment-stone-small"] = 3,
    ["cataclysm:meteorfragment-stone-large"] = 2, ["craftablelocusts:parts-head"] = 3 });
Expect("classesremoved", 1);
Expect("meteorfragment", 1);
Expect("meteorcollection", 1);
Expect("locustparts", 1);
b.Inventory(new() { ["game:axe-iron"] = 1, ["game:hammer-iron"] = 1, ["game:hoe-iron"] = 1,
    ["game:saw-iron"] = 1, ["game:pickaxe-iron"] = 1, ["cataclysm:meteorfragment-stone-small"] = 1,
    ["cataclysm:meteorfragment-iron-small"] = 1, ["craftablelocusts:parts-head"] = 1,
    ["craftablelocusts:parts-limbs"] = 3, ["craftablelocusts:parts-lamp"] = 1 });
Expect("classesremoved", 5);
Expect("meteorcollection", 2);
Expect("locustparts", 3);
b.Inventory(new() { ["cartwrightscaravan:cartschematics-carts"] = 1 });
Expect("cartplans", 1);
Expect("cartwrightscaravan", 0);
b.Inventory(new() { ["cartwrightscaravan:cartsideboard-cloth-blue"] = 1 });
Expect("cartwrightscaravan", 1);
b.Event("place", "game:barrelcactus-normal");
b.Event("place", "game:barrel");
b.Event("place", "game:crate");
Expect("commercially", 2);
b.Inventory(new() { ["game:paperlantern-off"] = 1, ["gunsofhistory:handcannontube-iron"] = 1,
    ["vintagecanvas:paintjar-blue-raw"] = 1, ["em:ash-inorganic-rock-dry"] = 1, ["game:door-ruined-sleek1"] = 1 });
Expect("billposting", 0);
Expect("gunsofhistory", 1);
Expect("handcannon", 0);
Expect("vintagecanvas", 0);
Expect("ashes", 0);
Expect("survivalcomplements", 0);
b.Inventory(new() { ["game:paper-parchment"] = 1, ["gunsofhistory:handcannon-iron"] = 1,
    ["vintagecanvas:largecanvas-landscape-none-oak-north"] = 1, ["em:ash-organic-wood-dry"] = 1,
    ["game:beam-ridge-oak-free"] = 1, ["game:creature-locust-bronze-hacked"] = 1 });
foreach (var id in new[] { "billposting", "handcannon", "vintagecanvas", "ashes", "survivalcomplements", "locustfriend" })
    Expect(id, 1);
b.Event("aim", "vsroofing:roof-bare-east");
b.Event("aim", "modularbeds:doublebed-unassembled-left-head-north");
Expect("vsroofing", 0);
Expect("doublebed", 0);
b.Event("aim", "modularbeds:doublebed-feather-left-head-north");
b.Event("aim", "vsroofing:roof-filled-east");
b.Event("aim", "immersivemapsapi:mountedmap-papyrus");
b.Event("use", "loggingmod:sawhorse-east");
b.Event("client", "civilization");
foreach (var id in new[] { "doublebed", "vsroofing", "wallmap", "loggingmod", "vsscsmod" }) Expect(id, 1);

b = new(new Journal(), all);
b.Inventory(new() { ["vsslssmod:timberpart-angle"] = 3, ["vsslssmod:timberframe-rollers"] = 3,
    ["vsslssmod:copperbathtub-end"] = 1, ["bricklayers:stonerawtile-granite"] = 5 });
Expect("feedkit", 1);
Expect("logrollers", 0);
Expect("bath", 0);
Expect("tilepieces", 5);
b.Inventory(new() { ["vsslssmod:timberpart-angle"] = 1, ["vsslssmod:timberpart-feedrollers"] = 1,
    ["vsslssmod:timberpart-cradle"] = 1, ["vsslssmod:copperbathtub"] = 1,
    ["bricklayers:stonerawtile-granite"] = 5, ["bricklayers:stonerawtileshiny-granite"] = 1 });
Expect("feedkit", 3);
Expect("bath", 1);
Expect("tilepieces", 6);
b.Event("place", "vsslssmod:timberline-rollers-east");
b = new(Journal.Read(b.Data.Save()), all);
b.Event("place", "vsslssmod:timberline-rollers-south");
b.Event("place", "vsslssmod:timberline-rollers-south");
Expect("logrollers", 3);
b.Event("stand", "bricklayers:stonetiles-dull-granite");
b.Event("aim", "modularbeds:doublebed-feathercover-left-head-north");
b.Event("aim", "modularbeds:bed-haypillowhay-head-north");
Expect("polishedtiles", 0);
Expect("attributerenderinglibrary", 0);
b.Event("stand", "bricklayers:stonetiles-polished-granite");
b.Event("aim", "modularbeds:doublebed-feathercoverpillowhay-left-head-north");
b.Event("place", "modularbeds:doublemattress-feather-left-head-north");
Expect("polishedtiles", 1);
Expect("attributerenderinglibrary", 1);
Expect("bed", 1);

b.Inventory(new() { ["vinconomy:couponslicer-north"] = 8, ["vinconomy:shopcoupon"] = 2,
    ["vinconomy:stallcoupon"] = 2, ["game:egg-chicken-broken"] = 32, ["flowerbeds:trowelhead-iron"] = 1,
    ["stonequarry:rubblehammerhead-iron"] = 1, ["immersivewoodworking:pitsawblade-iron"] = 1,
    ["immersivewoodworking:barkspudhead-iron"] = 1 });
b.Event("look", "game:boatconstruction-sailed-oak");
b.Event("place", "game:stonebrickstairs-granite-up-east-free");
b.Event("ride", "game:tameddeer-moose-male-adult");
Expect("jaunt", 0);
Expect("trade", 4);
foreach (string id in new[] { "vinconomy", "eggs", "flowerbeds", "stonequarryrepckfipil", "immersivewoodworking", "walkableentities", "easybuilding" })
    Expect(id, 0);
b.Inventory(new() { ["vsslssmod:soap"] = 1, ["vinconomy:coupon"] = 4, ["vinconomy:gachaball"] = 4, ["vinconomy:shopshelf-east"] = 1,
    ["primitivesurvival:curedsmokedmeat-fish-cooked"] = 1, ["game:egg-chicken-raw"] = 32 });
b.Event("look", "game:boat-raft-oak");
b.Event("ride", "game:semitameddeer-albinoelk-male-adult");
Expect("jaunt", 1);
Expect("soapandlyecontinued", 1);
Expect("eggs", 32);
Expect("trade", 8);
Expect("vinconomy", 1);
Expect("ovensmoking", 1);
Expect("walkableentities", 1);

foreach (var n in all.Where(n => n.Target is not ("total" or "complete")))
{
    b = new(new Journal(),all);
    string code = n.Target.Split(',')[0].Replace("*","example");
    if (!code.Contains(':')) code = "game:" + code;
    switch (n.Action)
    {
        case "have": b.Inventory(new(){[code]=n.Goal}); break;
        case "kinds" when !n.Target.Contains(','):
            b.Inventory(Enumerable.Range(1,n.Goal).ToDictionary(i => code + i, _ => 1)); break;
        case "groups":
        case "kinds":
            b.Inventory(n.Target.Split(',').Select(p => p.Contains(':') ? p : "game:" + p)
                .ToDictionary(p => p.Replace("*", "example"), _ => 1)); break;
        case "signal": b.Signal(n.Target,n.Goal); break;
        default: for(int i=0;i<n.Goal;i++) b.Event(n.Action,n.Action=="client" ? n.Target : code); break;
    }
    Expect(n.Id,n.Goal);
}
Console.WriteLine($"{checks} checks passed.");
