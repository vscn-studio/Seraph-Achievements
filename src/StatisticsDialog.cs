using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace SeraphAchievements;

internal static class AchievementWindowLayout
{
    public const double StatsWidth = 480, TreeWidth = 816, Gap = 64;
    public static (double Fit, double Height, double Pad, double Top) Measure(ICoreClientAPI api)
    {
        double pad = GuiStyle.ElementToDialogPadding;
        double available = api.Render.FrameHeight / RuntimeEnv.GUIScale - 2 * pad - 64;
        double pairWidth = StatsWidth + Gap + TreeWidth;
        double fit = Math.Clamp(Math.Min((api.Render.FrameWidth / RuntimeEnv.GUIScale - 4 * pad) / pairWidth, available / 432), .25, 1);
        return (fit, Math.Clamp(available / fit, 432, 576), pad, 43);
    }
    public static double OuterHeight(double fit, double height, double pad) => 43 + height * fit + pad;
    public static double StatsCenter(double fit) => -(TreeWidth + Gap) / 2 * fit;
    public static double TreeCenter(double fit) => (StatsWidth + Gap) / 2 * fit;
}

internal sealed class StatisticsDialog(ICoreClientAPI api, Action closeOther) : GuiDialog(api)
{
    private const double ListTop = 4;
    private int[] values = new int[LifetimeStats.Count];
    private (int Width, int Height, float Scale) screen;
    private ElementBounds viewport = null!;
    private GuiElementScrollbar scrollbar = null!;
    private GuiElementConfigList statList = null!;
    private List<ConfigItem> items = [];
    private double fit;
    public override string ToggleKeyCombinationCode => AchievementClient.Key;
    public override double DrawOrder => 0.9;
    public override void OnGuiOpened() => Compose();

    public void SetStatistics(int[] next)
    {
        if (next.Length == LifetimeStats.Count) values = (int[])next.Clone();
        if (IsOpened() && screen == (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)) Update();
    }
    private CairoFont Font(double size) => CairoFont.WhiteSmallText().WithFontSize((float)(size * fit));

    private void Compose()
    {
        ClearComposers();
        screen = (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale);
        var (newFit, height, pad, top) = AchievementWindowLayout.Measure(capi);
        fit = newFit;
        double width = AchievementWindowLayout.StatsWidth * fit + 2 * pad;
        double outerHeight = AchievementWindowLayout.OuterHeight(fit, height, pad);
        var root = ElementBounds.Fixed(EnumDialogArea.CenterMiddle, AchievementWindowLayout.StatsCenter(fit), 0, width, outerHeight);
        ElementBounds Box(double bx, double by, double bw, double bh) =>
            ElementBounds.Fixed(pad + bx * fit, top + by * fit, bw * fit, bh * fit);

        viewport = Box(12, ListTop, 432, height - ListTop - 8);
        items = BuildItems();
        var listBounds = ElementBounds.Fixed(0, 0, viewport.fixedWidth, viewport.fixedHeight);
        var gui = capi.Gui.CreateCompo("vssamod-survival-stats", root)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, width, outerHeight))
            .AddDialogTitleBar(Lang.Get("vssamod:stats-title"), () => TryClose())
            .AddInset(viewport, 3, .85f)
            .BeginClip(viewport)
            .AddConfigList(items, (_, _) => { }, Font(14), listBounds, "stats-list")
            .EndClip();
        scrollbar = new GuiElementScrollbar(capi, Scroll, Box(450, ListTop - 5, 20, height - ListTop + 1));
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
        var result = new List<ConfigItem>(valuesText.Length);
        for (int i = 0; i < valuesText.Length; i++)
            result.Add(new ConfigItem { Key = Lang.Get("vssamod:stats-label-" + i), Value = valuesText[i] });
        return result;
    }
    private static string Distance(int value) => Lang.Get("vssamod:stats-distance", value.ToString("N0"));
    private string[] ValuesText() => [
        Lang.Get("vssamod:stats-value-0", values[0] / 3600, values[0] / 60 % 60, values[0] % 60),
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
        for (int i = 0; i < items.Count; i++) items[i].Value = text[i];
        statList.Refresh();
        UpdateScrollbar();
    }
    private void UpdateScrollbar()
    {
        statList.Autoheight();
        float visible = (float)viewport.InnerHeight;
        float total = (float)statList.innerBounds.InnerHeight;
        bool needsScroll = total > visible + 1;
        scrollbar.Bounds.fixedWidth = needsScroll ? 20 * fit : 0;
        scrollbar.Bounds.CalcWorldBounds();
        scrollbar.SetHeights(visible, total);
    }
    private void Scroll(float pixels)
    {
        statList.innerBounds.fixedY = 5 - pixels;
        statList.innerBounds.CalcWorldBounds();
    }
    public override void OnRenderGUI(float dt)
    {
        if (screen != (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)) Compose();
        base.OnRenderGUI(dt);
    }
    public override void OnGuiClosed() => closeOther();
}
