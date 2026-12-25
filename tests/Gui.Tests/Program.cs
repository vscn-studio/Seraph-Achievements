using SeraphAchievements;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
int checks = 0;
void Check(bool b, string text) { if (!b) throw new Exception(text); checks++; }
foreach (float scale in new[] { 1f, 1.5f, 2f })
{
    RuntimeEnv.GUIScale = scale;
    var root = ElementBounds.Fixed(0, 0, 816, 576);
    var view = ElementBounds.Fixed(5, 83, 394, 488).WithParent(root);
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
HotkeyChecks.Run(Check);
var sounds = new DiscoverySounds();
Check(!sounds.ShouldPlay(0), "no sound on progress sync alone");
sounds.Enqueue("vssamod-flint");
sounds.Enqueue("vssamod-knife");
Check(sounds.ShouldPlay(100), "first unlock plays immediately");
Check(!sounds.ShouldPlay(300), "simultaneous unlocks wait for their own banners");
Check(sounds.ShouldPlay(6100), "second unlock plays once");
Check(!sounds.ShouldPlay(12100), "empty queue stays silent");
sounds.Enqueue("lore-page");
sounds.Enqueue("vssamod-lore");
Check(!sounds.ShouldPlay(13000), "vanilla lore supplies its own sound");
Check(!sounds.ShouldPlay(18999), "lore banner still active");
Check(sounds.ShouldPlay(19000), "lore achievement follows the vanilla banner");
sounds.Enqueue("othermod-vssamod-flint");
Check(!sounds.ShouldPlay(25000), "other mods do not trigger achievement sounds");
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
