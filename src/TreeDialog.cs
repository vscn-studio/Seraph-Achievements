using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace SeraphAchievements;

internal sealed class TreeDialog(ICoreClientAPI api, Dictionary<int,int> progress, Action<string> onActivity) : GuiDialog(api)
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
    private int[] stats = new int[LifetimeStats.Count];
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
    private string State(Node n) => Done(n) ? "已达成" : n.Goal == 1 ? "尚未达成" : $"{values[n.Index]} / {n.Goal}";
    private string Summary => $"已达成  {active.Count(Done)} / {active.Length}";
    private CairoFont Font(double size) => CairoFont.WhiteSmallText().WithFontSize((float)(size * fit));

    private void Compose()
    {
        ClearComposers();
        searchInput = null;
        dirty = false;
        screen = (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale);
        double pad = GuiStyle.ElementToDialogPadding;
        double available = screen.Height / screen.Scale - 2 * pad - 64;
        const double statsWidth = 250, gap = 12, contentWidth = 816;
        double totalWidth = statsWidth + gap + contentWidth;
        fit = Math.Clamp(Math.Min((screen.Width / screen.Scale - 4 * pad) / totalWidth, available / 432), .25, 1);
        double height = Math.Clamp(available / fit, 432, 576);
        double top = 43, width = totalWidth * fit + 2 * pad, outerHeight = top + height * fit + pad;
        var root = ElementBounds.Fixed(EnumDialogArea.CenterMiddle, 0, 0, width, outerHeight);
        ElementBounds Box(double x, double y, double w, double h) =>
            ElementBounds.Fixed(pad + x * fit, top + y * fit, w * fit, h * fit);
        ElementBounds BookBox(double x, double y, double w, double h) => Box(262 + x, y, w, h);
        active = Catalog.All.Where(n => values.ContainsKey(n.Index)).ToArray();
        if (selected == null || !active.Contains(selected)) selected = active.FirstOrDefault();
        var gui = capi.Gui.CreateCompo("vssamod-tree", root)
            .AddShadedDialogBG(ElementBounds.Fixed(0,0,width,outerHeight))
            .AddDialogTitleBar(Lang.Get("vssamod:title"), () => TryClose());
        if (active.Length == 0)
        {
            SingleComposer = gui.AddStaticText("正在同步成就记录……", Font(20), EnumTextOrientation.Center,
                BookBox(0,height/2-15,816,32)).Compose();
            SingleComposer.UnfocusOwnElements();
            return;
        }

        // The cell list and its images share the handbook's native clip and scroll coordinates.
        viewport = BookBox(5, 83, 394, height - 88);
        list = new GuiElementCellList<Node>(capi, ElementBounds.Fixed(0, 0, viewport.fixedWidth, 0),
            (node, bounds) => new Card(this, node, bounds), active)
        {
            unscaledCellSpacing = (int)Math.Round(5 * fit),
            UnscaledCellVerPadding = (int)Math.Round(5 * fit),
            UnscaledCellHorPadding = (int)Math.Round(13 * fit)
        };
        scrollbar = new GuiElementScrollbar(capi, Scroll, BookBox(410,78,20,height-78));
        double extra = height - 432;
        double size = extra >= 104 ? 144 : 96;
        ElementBounds Detail(double y, double h) => BookBox(462,y,342,h);
        CairoFont Center(double size) => Font(size).WithOrientation(EnumTextOrientation.Center);
        SingleComposer = gui.AddStaticText("生存统计",Font(20),Box(12,0,238,32))
            .AddInset(Box(0,36,250,height-36),3,.85f)
            .AddStaticText("仅累计生存模式",Font(14),Box(12,48,226,26))
            .AddDynamicText("",Font(16),Box(16,86,218,30),"stat-time")
            .AddDynamicText("",Font(16),Box(16,121,218,30),"stat-placed")
            .AddDynamicText("",Font(16),Box(16,156,218,30),"stat-broken")
            .AddDynamicText("",Font(16),Box(16,191,218,30),"stat-used")
            .AddDynamicText("",Font(16),Box(16,226,218,30),"stat-kills")
            .AddDynamicText("",Font(16),Box(16,261,218,30),"stat-rides")
            .AddDynamicText("",Font(16),Box(16,296,218,30),"stat-deaths")
            .AddDynamicText("",Font(16),Box(16,331,218,30),"stat-walk")
            .AddDynamicText("",Font(16),Box(16,366,218,30),"stat-swim")
            .AddStaticText("累计数值跨世界保存",Font(13),Box(16,height-44,218,28))
            .AddStaticText("成就记录",Font(20),BookBox(0,0,164,32))
            .AddDynamicText(Summary,Font(16).WithOrientation(EnumTextOrientation.Right),BookBox(166,4,238,29),"summary")
            .AddTextInput(BookBox(0,36,430,32), Search, Font(16), "search")
            .AddInset(BookBox(0,78,404,height-78),3,.85f)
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
        searchInput.SetPlaceHolderText("搜索成就、条件或模组……");
        searchInput.SetValue(query, false);
        FilterList(false);
        UpdateStatistics();
        SingleComposer.UnfocusOwnElements();
    }

    public void SetStatistics(int[] values)
    {
        stats = values.Length == LifetimeStats.Count ? values : new int[LifetimeStats.Count];
        if (IsOpened() && active.Length > 0) UpdateStatistics();
    }
    private void UpdateStatistics()
    {
        string[] keys = ["stat-time", "stat-placed", "stat-broken", "stat-used", "stat-kills", "stat-rides", "stat-deaths", "stat-walk", "stat-swim"];
        string[] labels = [
            $"生存时长　{stats[0] / 3600} 小时 {stats[0] / 60 % 60} 分",
            $"放置方块　{stats[1]:N0}", $"挖掘方块　{stats[2]:N0}", $"交互次数　{stats[3]:N0}",
            $"击败生物　{stats[4]:N0}", $"骑乘次数　{stats[5]:N0}", $"死亡次数　{stats[6]:N0}",
            $"徒步距离　{stats[7]:N0} 格", $"游泳距离　{stats[8]:N0} 格"];
        for (int i = 0; i < keys.Length; i++) SingleComposer.GetDynamicText(keys[i]).SetNewText(labels[i]);
    }

    private string Source(Node n) => n.Gate is "" or "!lore" ? "原版游戏" : capi.ModLoader.GetMod(n.Mod)?.Info.Name ?? n.Mod;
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
        SingleComposer.GetDynamicText("empty").SetNewText(matches.Length == 0 ? "没有找到匹配的成就" : "");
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
