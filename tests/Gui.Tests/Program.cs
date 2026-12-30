using SeraphAchievements;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
int checks = 0;
void Check(bool b, string text) { if (!b) throw new Exception(text); checks++; }
var stats = new LifetimeStats();
Check(stats.Values.Length == 15, "legacy statistic indexes are stable");
StatisticsChecks.Run(Check, args);
// Compile the packaged methods against the current game DLLs. Building the sources
// separately for each version alone cannot detect a changed API return type.
foreach (string path in args.Where(a => a.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
{
    using var zip = ZipFile.OpenRead(path);
    Check(zip.Entries.Select(e => e.FullName).Order().SequenceEqual(new[] {
        "modinfo.json", "vssamod.dll", "LICENSE", "CHANGELOG.md", "ASSET-CREDITS.md",
        "assets/vssamod/lang/en.json", "assets/vssamod/lang/zh-cn.json"
    }.Order()), "package includes only the mod, translations and notices");
    using var dll = zip.GetEntry("vssamod.dll")!.Open();
    using var data = new MemoryStream();
    dll.CopyTo(data);
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
        BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    int count = 0;
    foreach (var type in Assembly.Load(data.ToArray()).GetTypes())
    foreach (var method in type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags)))
    {
        if (method.ContainsGenericParameters || method.IsAbstract) continue;
        RuntimeHelpers.PrepareMethod(method.MethodHandle);
        count++;
    }
    Console.WriteLine($"{path} loaded, {count} methods prepared");
}
Check(stats.Add(1, 7) && stats.Values[1] == 7 && !stats.Add(1, 0), "statistics add positive amounts");
Check(stats.Max(11, 120) && stats.Values[11] == 120 && !stats.Max(11, 80), "maximum statistics only increase");
foreach (float scale in new[] { 1f, 1.5f, 2f })
{
    RuntimeEnv.GUIScale = scale;
    var root = ElementBounds.Fixed(0, 0, 816, 576);
    var view = ElementBounds.Fixed(5, 83, 394, 488).WithParent(root);
    view.CalcWorldBounds();
    var bounds = ElementBounds.Fixed(0, 0, 394, 0).WithParent(view);
    using var list = new GuiElementCellList<Node>(null!, bounds, (n, b) => new Cell(n, b), Catalog.All)
    {
        unscaledCellSpacing = 5,
        UnscaledCellVerPadding = 5,
        UnscaledCellHorPadding = 13
    };
    list.InsideClipBounds = view;
    list.BeforeCalcBounds();
    var identities = list.elementCells.ToArray();
    foreach (var cell in identities)
    {
        double top = cell.Bounds.fixedY * scale;
        double position = TreeDialog.CenterPosition(cell.Bounds, view.InnerHeight, bounds.OuterHeight);
        Check(top >= position && top + cell.Bounds.OuterHeight <= position + view.InnerHeight, "revealed card fully visible");
    }
    foreach (string query in new[] { "", "铜", "BETTERhandbook", "不存在的成就", "   ", "原版 石上", "" })
    {
        var enabled = Catalog.All.Where(n => n.Enabled(_ => false, _ => false, true)).ToArray();
        var included = enabled.Where(n => AchievementSearch.Matches(n, query, "原版游戏")).ToHashSet();
        TreeDialog.FilterCards(list, included.ToArray(), c => ((Cell)c).Node);
        double height = 5 + included.Count * (58 + 5 + 2 * 5);
        Check(Math.Abs(bounds.fixedHeight - height) < .01, "filtered height " + query);
        double prior = -1;
        foreach (Cell c in list.elementCells.Cast<Cell>().Where(c => included.Contains(c.Node)))
        {
            Check(c.Bounds.fixedY > prior, "position order " + c.Node.Id);
            Check(ReferenceEquals(c.InsideClipBounds, view), "clip retained"); prior = c.Bounds.fixedY;
        }
        if (TreeDialog.NativeFilter != null)
            Check(list.elementCells.SequenceEqual(identities), "native filtering preserves cell objects");
        else
            Check(list.elementCells.Cast<Cell>().Select(c => c.Node).SequenceEqual(included), "legacy list reload");
    }
}
Console.WriteLine($"{checks} native GUI list checks passed");
LanguageChecks.Run(Check);
ItemChecks.Run(Check, args);
foreach (var (width, height, scale) in new[] { (1920,1080,1f), (1920,1080,1.125f), (1366,768,1.5f), (1024,768,2f) })
{
    RuntimeEnv.GUIScale = scale;
    var screen = ElementBounds.Fixed(0, 0, width / scale, height / scale).WithParent(ElementBounds.Empty);
    screen.CalcWorldBounds();
    var layout = AchievementWindowLayout.Measure(width, height, scale);
    var statsWindow = layout.Root(true).WithParent(screen);
    var journal = layout.Root(false).WithParent(screen);
    statsWindow.CalcWorldBounds();
    journal.CalcWorldBounds();
    double gap = journal.absX - (statsWindow.absX + statsWindow.OuterWidth);
    Check(Math.Abs(gap - 12 * scale * layout.Fit) < .01, "scaled gap between outer window edges");
    Check(statsWindow.absX >= -.01 && Math.Abs(statsWindow.absX + journal.absX + journal.OuterWidth - width) < .01,
        "centered window pair fits screen");
    Check(statsWindow.absY == journal.absY && statsWindow.OuterHeight == journal.OuterHeight, "window edges align");
}
HotkeyChecks.Run(Check);
HudChecks.Run(Check);
if (args.Contains("--check-text"))
{
    HudChecks.CheckTranslations();
    ChatChecks.Run(Check);
}
Console.WriteLine($"{checks} total GUI checks passed");
sealed class Cell(Node node, ElementBounds bounds) : IGuiElementCell
{
    public Node Node => node;
    public ElementBounds Bounds => bounds;
    public ElementBounds InsideClipBounds { get; set; } = null!;
    public string MouseOverCursor => null!;
    public void UpdateCellHeight() => bounds.fixedHeight = 58;
    public void OnRenderInteractiveElements(ICoreClientAPI api, float dt) { }
    public void OnMouseDownOnElement(MouseEvent args, int index) { }
    public void OnMouseUpOnElement(MouseEvent args, int index) { }
    public void OnMouseMoveOnElement(MouseEvent args, int index) { }
    public void Dispose() { }
}
