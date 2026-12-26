using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace SeraphAchievements;

internal static class AchievementWindowLayout
{
    public const double StatsWidth = 480, TreeWidth = 816, Gap = 14;
    public static (double Fit, double Height, double Pad, double Top) Measure(ICoreClientAPI api)
    {
        double pad = GuiStyle.ElementToDialogPadding;
        double available = api.Render.FrameHeight / RuntimeEnv.GUIScale - 2 * pad - 64;
        double pairWidth = StatsWidth + Gap + TreeWidth;
        double fit = Math.Clamp(Math.Min((api.Render.FrameWidth / RuntimeEnv.GUIScale - 4 * pad) / pairWidth, available / 432), .25, 1);
        return (fit, Math.Clamp(available / fit, 432, 576), pad, 43);
    }
    public static double OuterHeight(double fit, double height, double pad) => 43 + height * fit + pad;
}

internal sealed class StatisticsDialog(ICoreClientAPI api, Action closeOther) : GuiDialog(api)
{
    private int[] values = new int[LifetimeStats.Count];
    private (int Width, int Height, float Scale) screen;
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
        double x = -(AchievementWindowLayout.TreeWidth + AchievementWindowLayout.Gap) / 2 * fit;
        var root = ElementBounds.Fixed(EnumDialogArea.CenterMiddle, x, 0, width, outerHeight);
        ElementBounds Box(double bx, double by, double bw, double bh) =>
            ElementBounds.Fixed(pad + bx * fit, top + by * fit, bw * fit, bh * fit);
        var gui = capi.Gui.CreateCompo("vssamod-survival-stats", root)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, width, outerHeight))
            .AddDialogTitleBar(Lang.Get("vssamod:stats-title"), () => TryClose())
            .AddInset(Box(0, 0, AchievementWindowLayout.StatsWidth, height), 3, .85f)
            .AddStaticText(Lang.Get("vssamod:stats-scope"), Font(14), Box(14, 8, 452, 28));

        gui.AddStaticText(Lang.Get("vssamod:stats-travel"), Font(15), Box(16, 46, 218, 28));
        gui.AddStaticText(Lang.Get("vssamod:stats-life"), Font(15), Box(248, 46, 218, 28));
        for (int i = 0; i < 8; i++)
            gui.AddDynamicText("", Font(14), Box(16, 80 + i * 43, 218, 36), "travel-" + i);
        for (int i = 0; i < 7; i++)
            gui.AddDynamicText("", Font(14), Box(248, 80 + i * 43, 218, 36), "life-" + i);
        SingleComposer = gui.Compose();
        Update();
    }

    private static string Distance(int value) => Lang.Get("vssamod:stats-distance", value.ToString("N0"));
    private void Update()
    {
        string[] travel = [
            Lang.Get("vssamod:stats-value-0", values[0] / 3600, values[0] / 60 % 60),
            Lang.Get("vssamod:stats-value-1", values[10].ToString("N0")),
            Lang.Get("vssamod:stats-value-2", Distance(values[7])),
            Lang.Get("vssamod:stats-value-3", Distance(values[8])),
            Lang.Get("vssamod:stats-value-4", Distance(values[9])),
            Lang.Get("vssamod:stats-value-5", Distance(values[11])),
            Lang.Get("vssamod:stats-value-6", values[12].ToString("N0")),
            Lang.Get("vssamod:stats-value-7", values[13].ToString("N0"))
        ];
        string[] life = [
            Lang.Get("vssamod:stats-value-8", values[1].ToString("N0")),
            Lang.Get("vssamod:stats-value-9", values[2].ToString("N0")),
            Lang.Get("vssamod:stats-value-10", values[3].ToString("N0")),
            Lang.Get("vssamod:stats-value-11", values[4].ToString("N0")),
            Lang.Get("vssamod:stats-value-12", values[6].ToString("N0")),
            Lang.Get("vssamod:stats-value-13", values[5].ToString("N0")),
            Lang.Get("vssamod:stats-value-14", values[14].ToString("N0"))
        ];
        for (int i = 0; i < travel.Length; i++) SingleComposer.GetDynamicText("travel-" + i).SetNewText(travel[i]);
        for (int i = 0; i < life.Length; i++) SingleComposer.GetDynamicText("life-" + i).SetNewText(life[i]);
    }

    public override void OnRenderGUI(float dt)
    {
        if (screen != (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale)) Compose();
        base.OnRenderGUI(dt);
    }
    public override void OnGuiClosed() => closeOther();
}
