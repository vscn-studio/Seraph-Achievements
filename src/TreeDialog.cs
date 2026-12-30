using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace SeraphAchievements;

internal sealed class TreeDialog(ICoreClientAPI api, AchievementItems itemRenderer, Dictionary<int,int> progress, Action<string> onActivity, Action closeOther) : GuiDialog(api)
{
    private readonly Dictionary<int,int> values = progress;
    private readonly Action<string> report = onActivity;
    private readonly AchievementItems items = itemRenderer;
    private Node[] active = [];
    private readonly Dictionary<int, string> searchText = [];
    private string locale = "";
    private Node? selected;
    private GuiElementCellList<Node> list = null!;
    private ElementBounds viewport = null!;
    private GuiElementScrollbar scrollbar = null!;
    private GuiElementTextInput? searchInput;
    private string query = "";
    private (int Width,int Height,float Scale) screen;
    private bool dirty, reportedHanSearch;
    private double offset, fit;
    public override string ToggleKeyCombinationCode => AchievementClient.Key;
    public override void OnGuiOpened() => Compose();
    public void Refresh() => dirty = true;
    public bool SearchFocused => IsOpened() && searchInput?.HasFocus == true;

    public bool Reveal(Node node)
    {
        query = "";
        selected = node;
        if (!IsOpened())
        {
            if (!TryOpen()) return false;
        }
        else
        {
            capi.Gui.RequestFocus(this);
            if (dirty) Compose();
            else
            {
                if (searchInput != null) SetSearchValue(searchInput, "");
                FilterList(true);
            }
        }
        var card = list.elementCells.Cast<Card>().First(c => c.Node == node);
        scrollbar.CurrentYPosition = CenterPosition(card.Bounds, viewport.InnerHeight, list.Bounds.OuterHeight);
        MoveList(scrollbar.CurrentYPosition);
        return true;
    }

    internal static float CenterPosition(ElementBounds row, double height, double total) =>
        (float)Math.Clamp(row.fixedY * RuntimeEnv.GUIScale + (row.OuterHeight - height) / 2, 0, Math.Max(0, total - height));

    private bool Done(Node n) => values[n.Index] >= n.Goal;
    private string State(Node n) => Done(n) ? Lang.Get("vssamod:achieved") : n.Goal == 1 ? Lang.Get("vssamod:not-yet-achieved") : $"{values[n.Index]} / {n.Goal}";
    private CairoFont Font(double size) => CairoFont.WhiteSmallText().WithFontSize((float)(size * fit));

    private void Compose()
    {
        ClearComposers();
        searchInput = null;
        dirty = false;
        locale = Lang.CurrentLocale;
        searchText.Clear();
        screen = (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale);
        var layout = AchievementWindowLayout.Measure(screen.Width, screen.Height, screen.Scale);
        fit = layout.Fit;
        double height = layout.Height;
        var root = layout.Root(left: false);
        active = Catalog.All.Where(n => values.ContainsKey(n.Index)).ToArray();
        if (selected == null || !active.Contains(selected)) selected = active.FirstOrDefault();
        var gui = capi.Gui.CreateCompo("vssamod-tree", root)
            .AddShadedDialogBG(ElementBounds.Fixed(0,0,root.fixedWidth,root.fixedHeight))
            .AddDialogTitleBar(Lang.Get("vssamod:title"), () => TryClose());
        if (active.Length == 0)
        {
            SingleComposer = gui.AddStaticText(Lang.Get("vssamod:syncing"), Font(20), EnumTextOrientation.Center,
                layout.Box(0,height/2-15,816,32)).Compose();
            SingleComposer.UnfocusOwnElements();
            return;
        }

        // The cell list and its images share the handbook's native clip and scroll coordinates.
        viewport = layout.Box(5, 51, 394, height - 56);
        list = new GuiElementCellList<Node>(capi, ElementBounds.Fixed(0, 0, viewport.fixedWidth, 0),
            (node, bounds) => new Card(this, node, bounds), active)
        {
            unscaledCellSpacing = (int)Math.Round(5 * fit),
            UnscaledCellVerPadding = (int)Math.Round(5 * fit),
            UnscaledCellHorPadding = (int)Math.Round(13 * fit)
        };
        scrollbar = new GuiElementScrollbar(capi, Scroll, layout.Box(410,46,20,height-46));
        double extra = height - 432;
        double size = extra >= 104 ? 144 : 96;
        ElementBounds Detail(double y, double h) => layout.Box(462,y,342,h);
        CairoFont Center(double size) => Font(size).WithOrientation(EnumTextOrientation.Center);
        SingleComposer = gui.AddTextInput(layout.Box(0,4,430,32), Search, Font(16), "search")
            .AddInset(layout.Box(0,46,404,height-46),3,.85f)
            .BeginClip(viewport)
                .AddInteractiveElement(list,"list")
            .EndClip()
            .AddInteractiveElement(scrollbar,"scroll")
            .AddDynamicText("",Center(17),layout.Box(12,63,380,60),"empty")
            .AddDynamicText("",Center(16),Detail(4,29),"branch")
            .AddInteractiveElement(new SelectedItem(capi,layout.Box(633-size/2,40+extra*.14,size,size),this),"item")
            .AddDynamicText("",Center(24),Detail(147+extra*.54,39),"name")
            .AddDynamicText("",Center(17),Detail(186+extra*.54,32),"state")
            .AddInset(layout.Box(450,223+extra*.57,366,83+extra*.14),3,.85f)
            .AddDynamicText("",Center(17),Detail(236+extra*.64,65),"condition")
            .AddDynamicText("",Center(16),Detail(322+extra*.79,59),"flavor")
            .AddDynamicText("",Center(14),Detail(height-46,46),"source")
            .Compose();
        searchInput = SingleComposer.GetTextInput("search");
        searchInput.SetPlaceHolderText(Lang.Get("vssamod:search-placeholder"));
        SetSearchValue(searchInput, query);
        FilterList(false);
        SingleComposer.UnfocusOwnElements();
    }

    private string Source(Node n) => AchievementText.Source(n, n.Gate is "" or "!lore" ? null : capi.ModLoader.GetMod(n.Mod)?.Info?.Name);

    // SetValue(string, bool) changed its return type from void to bool in 1.23.
    private static readonly System.Reflection.MethodInfo SetValue =
        typeof(GuiElementTextInput).GetMethod("SetValue", [typeof(string), typeof(bool)])!;
    private static void SetSearchValue(GuiElementTextInput input, string text) => SetValue.Invoke(input, [text, false]);

    // Keep the same assembly usable on 1.22.3, which only supports ReloadCells.
    internal static readonly Action<GuiElementCellList<Node>, System.Func<IGuiElementCell, bool>>? NativeFilter =
        typeof(GuiElementCellList<Node>).GetMethod("FilterCells", [typeof(System.Func<IGuiElementCell, bool>)])
            ?.CreateDelegate<Action<GuiElementCellList<Node>, System.Func<IGuiElementCell, bool>>>();

    internal static void FilterCards(GuiElementCellList<Node> cells, Node[] matches, System.Func<IGuiElementCell, Node> node)
    {
        if (NativeFilter == null)
        {
            cells.ReloadCells(matches);
            return;
        }
        var included = matches.ToHashSet();
        NativeFilter(cells, cell => included.Contains(node(cell)));
    }
    private void Search(string text)
    {
        query = text;
        FilterList(true);
        if (!reportedHanSearch && selected != null && text.Any(c => c is >= '\u4e00' and <= '\u9fff'))
        {
            reportedHanSearch = true;
            report("hansearch");
        }
    }
    private void FilterList(bool resetScroll)
    {
        bool Matches(Node n)
        {
            if (!searchText.TryGetValue(n.Index, out var text))
                searchText[n.Index] = text = AchievementText.EnglishSearchText(n);
            return AchievementSearch.Matches(n, query, Source(n), text);
        }
        var matches = string.IsNullOrWhiteSpace(query) ? active : active.Where(Matches).ToArray();
        FilterCards(list, matches, cell => ((Card)cell).Node);
        if (selected == null || !matches.Contains(selected)) selected = matches.FirstOrDefault();
        SingleComposer.GetDynamicText("empty").SetNewText(matches.Length == 0 ? Lang.Get("vssamod:no-results") : "");
        if (selected != null) ShowDetails(selected);
        else foreach (string key in new[] { "branch", "name", "state", "condition", "flavor", "source" })
            SingleComposer.GetDynamicText(key).SetNewText("");
        float visible = (float)viewport.InnerHeight;
        float total = Math.Max(visible, (float)list.Bounds.OuterHeight);
        float position = resetScroll ? 0 : (float)(offset * fit * screen.Scale);
        scrollbar.SetHeights(visible, total);
        scrollbar.CurrentYPosition = Math.Clamp(position, 0, total - visible);
        MoveList(scrollbar.CurrentYPosition);
    }

    private void MoveList(float pixels)
    {
        offset = pixels / screen.Scale / fit;
        list.Bounds.fixedY = -pixels / screen.Scale;
        list.Bounds.CalcWorldBounds();
    }
    private void Scroll(float pixels)
    {
        if (Math.Abs(list.Bounds.absFixedY + pixels) < .01) return;
        MoveList(pixels);
        report("scroll");
    }
    private void ShowDetails(Node n)
    {
        selected = n;
        void Set(string key,string value) => SingleComposer.GetDynamicText(key).SetNewText(value);
        Set("branch", AchievementText.Chapter(n) + "  ·  " + AchievementText.Branch(n));
        Set("name", AchievementText.Title(n));
        Set("state",State(n));
        Set("condition", AchievementText.Condition(n));
        Set("flavor", Lang.Get("vssamod:achievement-quote", AchievementText.Flavor(n)));
        Set("source", Source(n));
    }
    public override void OnRenderGUI(float dt)
    {
        if (locale != Lang.CurrentLocale || screen != (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)
            || dirty && !active.SequenceEqual(Catalog.All.Where(n => values.ContainsKey(n.Index))))
            Compose();
        if (dirty && active.Length > 0)
        {
            if (selected != null) ShowDetails(selected);
        }
        dirty = false;
        base.OnRenderGUI(dt);
    }
    public override void OnMouseWheel(MouseWheelEventArgs args)
    {
        if (!args.IsHandled && SingleComposer.Bounds.PointInside(capi.Input.MouseX,capi.Input.MouseY))
            base.OnMouseWheel(args);
    }
    public override void OnGuiClosed()
    {
        closeOther();
    }

    private sealed class SelectedItem(ICoreClientAPI api, ElementBounds bounds, TreeDialog owner) : GuiElement(api, bounds)
    {
        public override void ComposeElements(Cairo.Context ctx, Cairo.ImageSurface surface) { }
        public override void RenderInteractiveElements(float dt)
        {
            if (owner.selected is { } selected)
                owner.items.Render(selected, Bounds, 0, 0, Bounds.fixedWidth, dt);
        }
    }

    // Let the game handle all cell styling, button states and pointer feedback.
    private sealed class Card(TreeDialog owner, Node node, ElementBounds bounds) : IGuiElementCell
    {
        public Node Node => node;
        public ElementBounds Bounds => bounds;
        public ElementBounds InsideClipBounds { get; set; } = null!;
        public string MouseOverCursor => null!;
        private GuiElementMainMenuCell? cell;
        private int last = -1;
        public void UpdateCellHeight() => bounds.fixedHeight = 58 * owner.fit;
        public void OnRenderInteractiveElements(ICoreClientAPI api, float dt)
        {
            int value = owner.values[node.Index];
            if (cell == null || value != last)
            {
                cell?.Dispose();
                last = value;
                var entry = new SavegameCellEntry {
                    Title = AchievementText.Title(node), DetailText = AchievementText.Chapter(node) + "    ·    " + owner.State(node),
                    TitleFont = owner.Font(20), DetailTextFont = owner.Font(15), Enabled = true
                };
                if (owner.Done(node)) entry.DetailTextFont.WithColor(GuiStyle.SuccessTextColor);
                cell = new GuiElementMainMenuCell(api,entry,bounds) {
                    ShowModifyIcons = false, InsideClipBounds = InsideClipBounds,
                    MainTextWidthSub = 60 * owner.fit * RuntimeEnv.GUIScale
                };
            }
            cell.cellEntry.Selected = owner.selected == node;
            cell.OnRenderInteractiveElements(api,dt);
            double size = 48 * owner.fit;
            owner.items.Render(node, bounds, bounds.fixedWidth - size, (bounds.fixedHeight - size) / 2, size, dt);
        }
        public void OnMouseDownOnElement(MouseEvent args,int index) { }
        public void OnMouseMoveOnElement(MouseEvent args,int index) { }
        public void OnMouseUpOnElement(MouseEvent args,int index)
        {
            if (args.Button != EnumMouseButton.Left || !InsideClipBounds.PointInside(args.X,args.Y)) return;
            args.Handled = true;
            owner.capi.Gui.PlaySound("toggleswitch");
            owner.ShowDetails(node);
            owner.report("detail");
        }
        public void Dispose() => cell?.Dispose();
    }
}
