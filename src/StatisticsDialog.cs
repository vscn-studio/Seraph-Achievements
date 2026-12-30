using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace SeraphAchievements;

internal readonly record struct AchievementWindowLayout(double Fit, double Height, double Padding)
{
    public const double StatsWidth = 480, TreeWidth = 816, Gap = 12, Top = 43;
    public static AchievementWindowLayout Measure(int width, int height, double scale)
    {
        double pad = GuiStyle.ElementToDialogPadding;
        double available = height / scale - 2 * pad - 64;
        double pairWidth = StatsWidth + Gap + TreeWidth;
        double fit = Math.Clamp(Math.Min((width / scale - 4 * pad) / pairWidth, available / 432), .25, 1);
        return new(fit, Math.Clamp(available / fit, 432, 576), pad);
    }

    // Measure the gap between the outer edges of the two padded windows.
    public ElementBounds Root(bool left) => ElementBounds.Fixed(EnumDialogArea.CenterMiddle,
        (left ? -TreeWidth - Gap : StatsWidth + Gap) * Fit / 2 + (left ? -Padding : Padding), 0,
        (left ? StatsWidth : TreeWidth) * Fit + 2 * Padding, Top + Height * Fit + Padding);
    public ElementBounds Box(double x, double y, double width, double height) =>
        ElementBounds.Fixed(Padding + x * Fit, Top + y * Fit, width * Fit, height * Fit);
}

internal sealed class StatisticsDialog(ICoreClientAPI api, Action closeOther) : GuiDialog(api)
{
    private const double ListTop = 4;
    private int[] values = new int[LifetimeStats.BaseCount];
    private string[] keys = [];
    private string locale = "";
    private readonly List<ConfigItem> counters = [];
    private (int Width, int Height, float Scale) screen;
    private ElementBounds viewport = null!;
    private GuiElementScrollbar scrollbar = null!;
    private GuiElementConfigList statList = null!;
    private List<ConfigItem> items = [];
    private double fit;
    public override string ToggleKeyCombinationCode => AchievementClient.Key;
    public override double DrawOrder => 0.9;
    public override void OnGuiOpened() => Compose();

    public void SetStatistics(int[] next, string[] nextKeys)
    {
        if (next.Length != LifetimeStats.BaseCount + nextKeys.Length) return;
        bool layoutChanged = !keys.SequenceEqual(nextKeys);
        if (!layoutChanged && values.SequenceEqual(next)) return;
        keys = nextKeys;
        values = next;
        if (!IsOpened()) return;
        if (layoutChanged) Compose();
        else if (screen == (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)) Update();
    }
    private CairoFont Font(double size) => CairoFont.WhiteSmallText().WithFontSize((float)(size * fit));

    private void Compose()
    {
        ClearComposers();
        locale = Lang.CurrentLocale;
        screen = (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale);
        var layout = AchievementWindowLayout.Measure(screen.Width, screen.Height, screen.Scale);
        fit = layout.Fit;
        double height = layout.Height;
        var root = layout.Root(left: true);

        viewport = layout.Box(12, ListTop, 432, height - ListTop - 8);
        items = BuildItems();
        var listBounds = ElementBounds.Fixed(16 * fit, 0, 400 * fit, viewport.fixedHeight);
        var gui = capi.Gui.CreateCompo("vssamod-survival-stats", root)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, root.fixedWidth, root.fixedHeight))
            .AddDialogTitleBar(Lang.Get("vssamod:stats-title"), () => TryClose())
            .AddInset(viewport, 3, .85f)
            .BeginClip(viewport)
            .AddConfigList(items, (_, _) => { }, Font(18), listBounds, "stats-list")
            .EndClip();
        scrollbar = new GuiElementScrollbar(capi, Scroll, layout.Box(450, ListTop - 5, 20, height - ListTop + 1));
        gui.AddInteractiveElement(scrollbar, "scroll");
        SingleComposer = gui.Compose();
        statList = SingleComposer.GetConfigList("stats-list");
        statList.leftWidthRel = .59;
        statList.rightWidthRel = .37;
        statList.stdFont = Font(18);
        statList.titleFont = statList.stdFont.Clone().WithWeight(Cairo.FontWeight.Bold);
        statList.Refresh();
        UpdateScrollbar();
    }

    private List<ConfigItem> BuildItems()
    {
        string[] valuesText = ValuesText();
        var result = new List<ConfigItem>(values.Length);
        counters.Clear();
        for (int i = 0; i < valuesText.Length; i++)
            result.Add(new ConfigItem { Key = Lang.Get("vssamod:stats-label-" + i), Value = valuesText[i] });
        string group = "";
        for (int i = 0; i < keys.Length; i++)
        {
            string next = StatRule.ById.TryGetValue(keys[i], out var rule) ? rule.Group : "mods";
            if (next != group)
            {
                result.Add(new ConfigItem { Type = EnumItemType.Title, Key = Lang.Get("vssamod:stats-group-" + next), Value = "" });
                group = next;
            }
            var item = new ConfigItem { Key = Lang.Get("vssamod:stats-label-" + keys[i]), Value = values[LifetimeStats.BaseCount + i].ToString("N0") };
            result.Add(item);
            counters.Add(item);
        }
        return result;
    }
    private static string Distance(int value) => Lang.Get("vssamod:stats-distance", value.ToString("N0"));
    private string[] ValuesText() => [
        Lang.Get("vssamod:stats-value-0", values[0] / 3600, values[0] / 60 % 60),
        Lang.Get("vssamod:stats-value-1", values[10].ToString("N0")),
        Lang.Get("vssamod:stats-value-2", Distance(values[7])),
        Lang.Get("vssamod:stats-value-3", Distance(values[8])),
        Lang.Get("vssamod:stats-value-4", Distance(values[9])),
        Lang.Get("vssamod:stats-value-5", Distance(values[11])),
        Lang.Get("vssamod:stats-value-6", values[12].ToString("N0")),
        Lang.Get("vssamod:stats-value-7", values[13].ToString("N0")),
        Lang.Get("vssamod:stats-value-8", values[1].ToString("N0")),
        Lang.Get("vssamod:stats-value-9", values[2].ToString("N0")),
        Lang.Get("vssamod:stats-value-10", values[3].ToString("N0")),
        Lang.Get("vssamod:stats-value-11", values[4].ToString("N0")),
        Lang.Get("vssamod:stats-value-12", values[6].ToString("N0")),
        Lang.Get("vssamod:stats-value-13", values[5].ToString("N0")),
        Lang.Get("vssamod:stats-value-14", values[14].ToString("N0"))
    ];
    private void Update()
    {
        string[] text = ValuesText();
        for (int i = 0; i < text.Length; i++) items[i].Value = text[i];
        for (int i = 0; i < counters.Count; i++) counters[i].Value = values[LifetimeStats.BaseCount + i].ToString("N0");
        statList.Refresh();
        UpdateScrollbar();
    }
    private void UpdateScrollbar()
    {
        float position = scrollbar.CurrentYPosition;
        float visible = (float)viewport.InnerHeight;
        float total = (float)statList.innerBounds.InnerHeight;
        bool needsScroll = total > visible + 1;
        scrollbar.Bounds.fixedWidth = needsScroll ? 20 * fit : 0;
        scrollbar.Bounds.CalcWorldBounds();
        scrollbar.SetHeights(visible, total);
        scrollbar.CurrentYPosition = Math.Clamp(position, 0, Math.Max(0, total - visible));
        Scroll(scrollbar.CurrentYPosition);
    }
    private void Scroll(float pixels)
    {
        statList.innerBounds.fixedY = 5 - pixels / RuntimeEnv.GUIScale;
        statList.innerBounds.CalcWorldBounds();
    }
    public override void OnRenderGUI(float dt)
    {
        if (locale != Lang.CurrentLocale || screen != (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)) Compose();
        base.OnRenderGUI(dt);
    }
    public override void OnGuiClosed() => closeOther();
}
