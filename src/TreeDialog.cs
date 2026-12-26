using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace SeraphAchievements;

internal sealed class TreeDialog(ICoreClientAPI api, Dictionary<int,int> progress, Action<string> onActivity, Action closeOther) : GuiDialog(api)
{
    private readonly Dictionary<int,int> values = progress;
    private readonly Action<string> report = onActivity;
    private readonly Dictionary<string, int> textures = [];
    private Node[] active = [];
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
                searchInput?.SetValue("", false);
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
    private string Summary => Lang.Get("vssamod:completion-summary", active.Count(Done), active.Length);
    private CairoFont Font(double size) => CairoFont.WhiteSmallText().WithFontSize((float)(size * fit));

    private void Compose()
    {
        ClearComposers();
        searchInput = null;
        dirty = false;
        screen = (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale);
        var (newFit, height, pad, top) = AchievementWindowLayout.Measure(capi);
        fit = newFit;
        double width = AchievementWindowLayout.TreeWidth * fit + 2 * pad;
        double outerHeight = AchievementWindowLayout.OuterHeight(fit, height, pad);
        double x = (AchievementWindowLayout.StatsWidth + AchievementWindowLayout.Gap) / 2 * fit;
        var root = ElementBounds.Fixed(EnumDialogArea.CenterMiddle, x, 0, width, outerHeight);
        ElementBounds Box(double x, double y, double w, double h) =>
            ElementBounds.Fixed(pad + x * fit, top + y * fit, w * fit, h * fit);
        active = Catalog.All.Where(n => values.ContainsKey(n.Index)).ToArray();
        if (selected == null || !active.Contains(selected)) selected = active.FirstOrDefault();
        var gui = capi.Gui.CreateCompo("vssamod-tree", root)
            .AddShadedDialogBG(ElementBounds.Fixed(0,0,width,outerHeight))
            .AddDialogTitleBar(Lang.Get("vssamod:title"), () => TryClose());
        if (active.Length == 0)
        {
            SingleComposer = gui.AddStaticText(Lang.Get("vssamod:syncing"), Font(20), EnumTextOrientation.Center,
                Box(0,height/2-15,816,32)).Compose();
            SingleComposer.UnfocusOwnElements();
            return;
        }

        // The cell list and its images share the handbook's native clip and scroll coordinates.
        viewport = Box(5, 83, 394, height - 88);
        list = new GuiElementCellList<Node>(capi, ElementBounds.Fixed(0, 0, viewport.fixedWidth, 0),
            (node, bounds) => new Card(this, node, bounds), active)
        {
            unscaledCellSpacing = (int)Math.Round(5 * fit),
            UnscaledCellVerPadding = (int)Math.Round(5 * fit),
            UnscaledCellHorPadding = (int)Math.Round(13 * fit)
        };
        scrollbar = new GuiElementScrollbar(capi, Scroll, Box(410,78,20,height-78));
        double extra = height - 432;
        double size = extra >= 104 ? 144 : 96;
        ElementBounds Detail(double y, double h) => Box(462,y,342,h);
        CairoFont Center(double size) => Font(size).WithOrientation(EnumTextOrientation.Center);
        SingleComposer = gui.AddStaticText(Lang.Get("vssamod:title"),Font(20),Box(0,0,164,32))
            .AddDynamicText(Summary,Font(16).WithOrientation(EnumTextOrientation.Right),Box(166,4,638,29),"summary")
            .AddTextInput(Box(0,36,430,32), Search, Font(16), "search")
            .AddInset(Box(0,78,404,height-78),3,.85f)
            .BeginClip(viewport)
                .AddInteractiveElement(list,"list")
            .EndClip()
            .AddInteractiveElement(scrollbar,"scroll")
            .AddDynamicText("",Center(17),Box(12,95,380,60),"empty")
            .AddDynamicText("",Center(16),Detail(4,29),"branch")
            .AddInteractiveElement(new Illustration(capi,Box(633-size/2,40+extra*.14,size,size),this),"art")
            .AddDynamicText("",Center(24),Detail(147+extra*.54,39),"name")
            .AddDynamicText("",Center(17),Detail(186+extra*.54,32),"state")
            .AddInset(Box(450,223+extra*.57,366,83+extra*.14),3,.85f)
            .AddDynamicText("",Center(17),Detail(236+extra*.64,65),"condition")
            .AddDynamicText("",Center(16),Detail(322+extra*.79,59),"flavor")
            .AddDynamicText("",Center(14),Detail(height-46,46),"source")
            .Compose();
        searchInput = SingleComposer.GetTextInput("search");
        searchInput.SetPlaceHolderText(Lang.Get("vssamod:search-placeholder"));
        searchInput.SetValue(query, false);
        FilterList(false);
        SingleComposer.UnfocusOwnElements();
    }

    private string Source(Node n) => n.Gate is "" or "!lore" ? Lang.Get("vssamod:source-base") : capi.ModLoader.GetMod(n.Mod)?.Info.Name ?? n.Mod;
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
        var matches = active.Where(n => AchievementSearch.Matches(n, query, Source(n))).ToArray();
        var included = matches.ToHashSet();
        list.FilterCells(cell => cell is Card card && included.Contains(card.Node));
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
        Set("branch", n.Chapter + "  ·  " + n.Branch);
        Set("name",n.Title);
        Set("state",State(n));
        Set("condition",n.Description);
        Set("flavor","「" + n.Flavor + "」");
        Set("source", Source(n));
    }
    public override void OnRenderGUI(float dt)
    {
        if (screen != (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)
            || dirty && !active.SequenceEqual(Catalog.All.Where(n => values.ContainsKey(n.Index))))
            Compose();
        if (dirty && active.Length > 0)
        {
            SingleComposer.GetDynamicText("summary").SetNewText(Summary);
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

    private void DrawIcon(Node node, double x, double y, double size)
    {
        if (!textures.TryGetValue(node.Id, out int textureId))
        {
            try
            {
                var asset = new AssetLocation("vssamod", $"textures/gui/achievements/{node.Id}.png");
                using var surface = GuiElement.getImageSurfaceFromAsset(capi, asset);
                textureId = capi.Gui.LoadCairoTexture(surface, false);
            }
            catch (Exception ex)
            {
                capi.Logger.Warning("Unable to load achievement illustration {0}: {1}", node.Id, ex.Message);
            }
            textures[node.Id] = textureId;
        }
        if (textureId > 0)
            capi.Render.Render2DTexturePremultipliedAlpha(textureId, (int)x, (int)y, (float)size, (float)size, 185);
    }

    private sealed class Illustration(ICoreClientAPI api, ElementBounds bounds, TreeDialog owner) : GuiElement(api, bounds)
    {
        public override void ComposeElements(Cairo.Context ctx, Cairo.ImageSurface surface) { }
        public override void RenderInteractiveElements(float dt)
        {
            if (owner.selected is { } selected)
                owner.DrawIcon(selected, Bounds.renderX, Bounds.renderY, Bounds.InnerWidth);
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
                    Title = node.Title, DetailText = node.Chapter + "    ·    " + owner.State(node),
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
            double scale = owner.fit * RuntimeEnv.GUIScale;
            owner.DrawIcon(node, bounds.absX + bounds.OuterWidth - 60*scale,
                bounds.absY + bounds.OuterHeight/2 - 24*scale, 48*scale);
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
    public override void Dispose()
    {
        foreach (int id in textures.Values) if (id > 0) capi.Render.GLDeleteTexture(id);
        textures.Clear();
        base.Dispose();
    }
}
