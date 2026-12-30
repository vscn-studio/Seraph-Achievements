using System.Reflection;
using SeraphAchievements;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Util;

internal static class ItemChecks
{
    public static void Run(Action<bool, string> check, string[] args)
    {
        var nodes = Catalog.All.ToDictionary(n => n.Id);
        var flint = new ItemStack(new Item { Code = new AssetLocation("game:flint") });
        flint.Attributes.SetString("variant", "handbook");
        var cache = new Dictionary<string, object>();
        var chest = new Block { Code = new AssetLocation("game:chest-north") };
        var cart = new Item { Code = new AssetLocation("yangtransport:enginecart-standard") };
        var gear = new Item { Code = new AssetLocation("game:gear-temporal") };
        var shelf = new Block { Code = new AssetLocation("foodshelves:eggshelf-normal-east") };
        List<CollectibleObject> registry = [
            chest, gear, shelf, new Item { Code = new AssetLocation("game:minecart") },
            new Item { Code = new AssetLocation("yangtransport:minecart"), IsMissing = true }, cart
        ];
        var world = Proxy.Create<IClientWorldAccessor>((method, _) => method == "get_Collectibles" ? registry : null);
        var calls = new List<(string Method, object?[] Args)>();
        var render = Proxy.Create<IRenderAPI>((method, values) => { calls.Add((method, values)); return null; });
        var api = Proxy.Create<ICoreClientAPI>((method, _) => method switch {
            "get_ObjectCache" => cache, "get_World" => world, "get_Render" => render, _ => null
        });
        var items = new AchievementItems(api);
        check(items.Get(nodes["flint"])?.Itemstack?.Item == gear, "registry available before handbook");
        cache["handbookallstacks"] = new[] { flint };
        var slot = items.Get(nodes["flint"])!;
        check(slot.Itemstack?.Attributes.GetString("variant") == "handbook" && slot.Itemstack != flint, "clone handbook stack with attributes");
        check(items.Get(nodes["flint"]) == slot && new AchievementItems(api).Get(nodes["flint"]) != slot, "world-local slot cache");
        check(items.Get(nodes["chest"])?.Itemstack?.Block == chest, "block absent from handbook");
        check(items.Get(nodes["railcart"])?.Itemstack?.Item == cart, "mod domain, missing item and secondary wildcard");
        check(items.Get(nodes["foodshelves"])?.Itemstack?.Block == shelf, "use another matching variant if the preferred one is unavailable");
        check(items.Get(nodes["filter"])?.Itemstack?.Item == gear, "unavailable collectible uses a game item");

        RuntimeEnv.GUIScale = 1.5f;
        var parent = ElementBounds.Fixed(50, 100, 360, 80).WithParent(ElementBounds.Empty);
        parent.CalcWorldBounds();
        items.Render(nodes["flint"], parent, 12, 16, 48, .02f, .5f);
        check(calls.Select(c => c.Method).SequenceEqual(["PushScissor", "RenderItemstackToGui", "PopScissor"]),
            "draw a live item with balanced clipping");
        var clip = (ElementBounds)calls[0].Args[0]!;
        check(calls[0].Args[1] is true && clip.InnerWidth == 72 && clip.InnerHeight == 72, "respect parent clip and GUI scale");
        var draw = calls[1].Args;
        check(draw[0] == slot && (double)draw[1]! == 129 && (double)draw[2]! == 210 && (int)draw[5]! >>> 24 == 128 &&
            draw[9] is false, "HUD slot center, opacity and hidden stack count");

        foreach (string directory in args.Where(Directory.Exists))
        {
            var codes = File.ReadLines(Path.Combine(directory, "items.txt")).Select(s => new AssetLocation(s)).ToLookup(c => c.Domain);
            var mods = File.ReadAllLines(Path.Combine(directory, "enabled.txt")).ToHashSet();
            int matched = 0;
            foreach (var n in Catalog.All)
            {
                var patterns = n.Icon.Split(',').Select(s => new AssetLocation(s)).ToArray();
                if (!patterns.Any(p => codes.Contains(p.Domain)) && !n.Enabled(mods.Contains, mods.Contains, true)) continue;
                check(patterns.Any(p => codes[p.Domain].Any(c => WildcardUtil.Match(p, c))), $"No matching item for {n.Id} in {directory}");
                matched++;
            }
            Console.WriteLine($"{directory} matched {matched} achievement icons");
        }
    }

    public class Proxy : DispatchProxy
    {
        private System.Func<string, object?[], object?> handler = null!;
        public static T Create<T>(System.Func<string, object?[], object?> handler) where T : class
        {
            var instance = Create<T, Proxy>();
            ((Proxy)(object)instance).handler = handler;
            return instance;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args) => handler(method!.Name, args!);
    }
}
