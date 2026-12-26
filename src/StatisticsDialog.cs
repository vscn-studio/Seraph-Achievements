using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace SeraphAchievements;

internal static class AchievementWindowLayout
{
    public const double StatsWidth = 480, TreeWidth = 816, Gap = 28;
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
    private const double RowHeight = 38, RowGap = 5, RowTop = 48;
    private int[] values = new int[LifetimeStats.Count];
    private (int Width, int Height, float Scale) screen;
    private ElementBounds viewport = null!;
    private GuiElementScrollbar scrollbar = null!;
    private ElementBounds[] rows = [];
    private double fit, offset, maxScroll, topOffset;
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
        topOffset = top;
        double width = AchievementWindowLayout.StatsWidth * fit + 2 * pad;
        double outerHeight = AchievementWindowLayout.OuterHeight(fit, height, pad);
        var root = ElementBounds.Fixed(EnumDialogArea.CenterMiddle, AchievementWindowLayout.StatsCenter(fit), 0, width, outerHeight);
        ElementBounds Box(double bx, double by, double bw, double bh) =>
            ElementBounds.Fixed(pad + bx * fit, top + by * fit, bw * fit, bh * fit);
        viewport = Box(12, RowTop, 432, height - RowTop - 8);
        double contentHeight = LifetimeStats.Count * (RowHeight + RowGap) - RowGap;
        var gui = capi.Gui.CreateCompo("vssamod-survival-stats", root)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, width, outerHeight))
            .AddDialogTitleBar(Lang.Get("vssamod:stats-title"), () => TryClose())
            .AddInset(viewport, 3, .85f)
            .BeginClip(viewport);
        rows = new ElementBounds[LifetimeStats.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = Box(18, RowTop + i * (RowHeight + RowGap), 420, RowHeight);
            gui.AddInset(rows[i], 2, .7f).AddDynamicText("", Font(14), rows[i], "stat-" + i);
        }
        gui.EndClip();
        scrollbar = new GuiElementScrollbar(capi, Scroll, Box(450, RowTop - 5, 20, height - RowTop + 1));
        gui.AddInteractiveElement(scrollbar, "scroll");
        SingleComposer = gui.Compose();
        float total = (float)(contentHeight * fit * RuntimeEnv.GUIScale);
        scrollbar.SetHeights((float)viewport.InnerHeight, total);
        maxScroll = Math.Max(0, total - viewport.InnerHeight);
        MoveList((float)(offset * fit * RuntimeEnv.GUIScale));
        Update();
    }

    private static string Distance(int value) => Lang.Get("vssamod:stats-distance", value.ToString("N0"));
    private string[] Text() => [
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
        string[] text = Text();
        for (int i = 0; i < text.Length; i++) SingleComposer.GetDynamicText("stat-" + i).SetNewText(text[i]);
    }
    private void MoveList(float pixels)
    {
        double scale = RuntimeEnv.GUIScale;
        offset = pixels / scale / fit;
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].fixedY = topOffset * fit + (RowTop + i * (RowHeight + RowGap) - offset) * fit;
            rows[i].CalcWorldBounds();
        }
    }
    private void Scroll(float pixels) => MoveList((float)Math.Clamp(pixels, 0, maxScroll));
    public override void OnRenderGUI(float dt)
    {
        if (screen != (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)) Compose();
        base.OnRenderGUI(dt);
    }
    public override void OnGuiClosed() => closeOther();
}
