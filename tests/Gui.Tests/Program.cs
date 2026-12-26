using SeraphAchievements;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
int checks = 0;
void Check(bool b, string text) { if (!b) throw new Exception(text); checks++; }
var stats = new LifetimeStats();
Check(stats.Values.Length == 15, "survival statistics schema includes all tracked values");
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
        list.FilterCells(c => included.Contains(((Cell)c).Node));
        double height = 5 + included.Count * (58 + 5 + 2 * 5);
        Check(Math.Abs(bounds.fixedHeight - height) < .01, "filtered height " + query);
        double prior = -1;
        foreach (Cell c in list.elementCells.Cast<Cell>().Where(c => included.Contains(c.Node)))
        {
            Check(c.Bounds.fixedY > prior, "position order " + c.Node.Id);
            Check(ReferenceEquals(c.InsideClipBounds, view), "clip retained"); prior = c.Bounds.fixedY;
        }
        Check(list.elementCells.SequenceEqual(identities), "native filtering preserves cell objects");
    }
}
Console.WriteLine($"{checks} native GUI list checks passed");
LanguageChecks.Run(Check);
foreach (double fit in new[] { .25, .5, 1.0 })
{
    double statsRight = AchievementWindowLayout.StatsCenter(fit) + AchievementWindowLayout.StatsWidth * fit / 2;
    double treeLeft = AchievementWindowLayout.TreeCenter(fit) - AchievementWindowLayout.TreeWidth * fit / 2;
    Check(treeLeft - statsRight >= AchievementWindowLayout.Gap * fit - .01, "achievement windows do not overlap");
}
HotkeyChecks.Run(Check);
HudChecks.Run(Check);
if (args.Contains("--preview"))
{
    HudChecks.Preview();
    ChatChecks.Preview(Check);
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
