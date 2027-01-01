using System.IO.Enumeration;
using System.Text.Json;

namespace SeraphAchievements;

internal sealed record Node(int Index, string Chapter, string Branch, string Id, string Icon,
    string Action, string Target, int Goal, string Title, string Description, string Flavor, string Gate,
    string ChapterId, string BranchId)
{
    public string Mod => Gate.TrimStart('~', '@');
    public bool Enabled(Func<string, bool> server, Func<string, bool> client, bool lore, bool timber = true) => Gate switch
    {
        "" => true,
        "!lore" => lore,
        // The interaction patch does not declare the mod that supplies its locomotives.
        "~yttenhancedinteractionfiltering" => server(Mod) && server("yangtransport"),
        "~cartcarryonpatch" => server(Mod) && server("cartwrightscaravan") && server("carryon"),
        "~vscngroundworks" when Id == "polishedtiles" => server(Mod) && server("bricklayers"),
        "~attributerenderinglibrary" => server(Mod) && server("modularbeds"),
        "vsslssmod" when Target.StartsWith("vsslssmod:timber", StringComparison.Ordinal) => server(Mod) && timber,
        _ when Gate[0] == '@' => client(Mod),
        _ when Gate[0] == '~' => server(Mod),
        _ => server(Gate)
    };
    private readonly string[] patterns = Target.Split(',').Select(x => x.Contains(':') ? x : "game:" + x).ToArray();
    public bool Matches(string code) => patterns.Any(x => FileSystemName.MatchesSimpleExpression(x, code, false));

    // Each pattern represents one category, independent of material, size or stack count.
    public int CountGroups(Dictionary<string, int> items)
    {
        int count = 0;
        foreach (string pattern in patterns)
        foreach (var (code, quantity) in items)
        {
            if (quantity <= 0 || !FileSystemName.MatchesSimpleExpression(pattern, code, false)) continue;
            count++;
            break;
        }
        return count;
    }
}

internal static class AchievementSearch
{
    public static bool Matches(Node node, string query, string source, string localized = "")
    {
        string text = string.Join(" ", node.Title, node.Description, node.Flavor, node.Chapter, node.Branch, node.Id, node.Mod, source, localized);
        return query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .All(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
}

internal static class Catalog
{
    public static readonly Node[] All = Load();
    public static readonly HashSet<string> ClientMods = All.Where(n => n.Gate.StartsWith('@')).Select(n => n.Mod).ToHashSet();
    private static readonly Dictionary<string, Node[]> stock = [];
    public static Node[] InventoryMatches(string code)
    {
        if (!stock.TryGetValue(code, out var rules))
            stock[code] = rules = All.Where(n => (n.Action is "have" or "kinds") && n.Matches(code)).ToArray();
        return rules;
    }
    private static Node[] Load()
    {
        using var reader = new StreamReader(typeof(Catalog).Assembly.GetManifestResourceStream("achievements")!);
        List<Node> list = [];
        HashSet<string> ids = [];
        string chapter = "", branch = "";
        string? chapterId = null, branchId = null;
        while (reader.ReadLine() is { } raw)
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line[0] == '#') { chapter = line[1..].Trim(); chapterId = null; branch = ""; continue; }
            if (line[0] == '>') { branch = line[1..].Trim(); branchId = null; continue; }
            var f = line.Split('|');
            if (f.Length is < 6 or > 7 || f.Any(string.IsNullOrWhiteSpace) || !ids.Add(f[0]) || chapter == "" || branch == "")
                throw new InvalidDataException(line);
            var t = f[2].Split(' ');
            var goal = t.Length == 3 ? int.Parse(t[2]) : 1;
            if (goal < 1 || t.Length is < 2 or > 3 || t[0] is not ("have" or "kinds" or "groups" or "signal" or "client" or "use" or "kill" or "look" or "aim" or "stand" or "place" or "break" or "ride"))
                throw new InvalidDataException(line);
            // Use the first achievement in each section as its translation key, even when hidden.
            chapterId ??= f[0];
            branchId ??= f[0];
            // "auto" reuses the ordered item/block patterns in the objective.
            string icon = f[1] == "auto" ? t[1] : f[1];
            list.Add(new(list.Count, chapter, branch, f[0], icon, t[0], t[1], goal, f[3], f[4], f[5],
                f.ElementAtOrDefault(6) ?? "", chapterId, branchId));
        }
        return list.ToArray();
    }
}

internal sealed class Journal
{
    public HashSet<string> Done { get; set; } = [];
    public Dictionary<string, int> Counts { get; set; } = [];
    public int Visits { get; set; }
    public byte[] Save() => JsonSerializer.SerializeToUtf8Bytes(this);
    public static Journal Read(byte[]? data) => data is { Length: > 0 } ? JsonSerializer.Deserialize<Journal>(data) ?? new() : new();
}

internal sealed class Progress
{
    public readonly Journal Data;
    public readonly Node[] Active;
    public readonly HashSet<int> Changed = [];
    public readonly List<Node> Awards = [];
    private readonly ILookup<string, Node> events;
    private readonly ILookup<string, Node> signals;
    private readonly int[] inventory = new int[Catalog.All.Length];
    public Progress(Journal data, IEnumerable<Node> nodes)
    {
        Data = data;
        Active = nodes.ToArray();
        events = Active.ToLookup(n => n.Action);
        signals = events["signal"].ToLookup(n => n.Target);
    }
    public int Value(Node n) => Data.Done.Contains(n.Id) ? n.Goal : Data.Counts.GetValueOrDefault(n.Id);
    private void Set(Node n, int value)
    {
        if (Data.Done.Contains(n.Id) || value == Value(n)) return;
        if (value >= n.Goal)
        {
            Data.Done.Add(n.Id);
            Data.Counts.Remove(n.Id);
            Awards.Add(n);
        }
        else if (value == 0) Data.Counts.Remove(n.Id);
        else Data.Counts[n.Id] = value;
        Changed.Add(n.Index);
    }
    public void Inventory(Dictionary<string, int> items, bool initial = false)
    {
        Array.Clear(inventory);
        foreach (var (code, count) in items)
            foreach (var n in Catalog.InventoryMatches(code)) inventory[n.Index] += n.Action == "kinds" ? 1 : count;
        foreach (var n in events["have"])
        {
            if (initial && inventory[n.Index] >= n.Goal && !Data.Done.Contains(n.Id))
                Data.Counts[n.Id] = n.Goal - 1;
            Set(n, inventory[n.Index]);
        }
        foreach (var n in events["kinds"]) Set(n, inventory[n.Index]);
        foreach (var n in events["groups"])
            if (!Data.Done.Contains(n.Id)) Set(n, n.CountGroups(items));
    }
    public void Event(string action, string code)
    {
        foreach (var n in events[action])
            if (n.Action == "client" ? n.Target == code : n.Matches(code)) Set(n, Value(n) + 1);
    }
    public void Signal(string id, int amount = 1)
    {
        foreach (var n in signals[id]) Set(n, id is "range" or "visit" ? Math.Max(Value(n), amount) : Value(n) + amount);
    }
    public void Milestones()
    {
        int count = Active.Count(n => n.Id != "complete" && Data.Done.Contains(n.Id));
        foreach (var n in signals["total"].OrderBy(n => n.Goal))
        {
            if (Data.Done.Contains(n.Id)) continue;
            Set(n, count);
            if (Data.Done.Contains(n.Id)) count++;
        }
        if (count == Active.Length - 1) Signal("complete");
    }
}
