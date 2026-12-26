using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace SeraphAchievements;

internal sealed class AwardQueue
{
    public const int Limit = 3;
    private const int HoldMs = 5000, FadeMs = 500;
    private readonly Queue<Node> pending = new();
    private readonly List<Entry> visible = new(Limit);
    public IReadOnlyList<Entry> Visible => visible;

    internal sealed class Entry(Node node, long start)
    {
        public Node Node { get; } = node;
        public float Opacity(long now) => Math.Clamp((start + HoldMs + FadeMs - now) / (float)FadeMs, 0, 1);
        public GuiComposer? Card;
    }

    public void Enqueue(int[] indices)
    {
        foreach (int i in indices)
            if ((uint)i < Catalog.All.Length) pending.Enqueue(Catalog.All[i]);
    }

    // Start the timer only when a slot is available. A simultaneous batch shares one sound.
    public bool Advance(long now)
    {
        while (visible.Count > 0 && visible[0].Opacity(now) <= 0)
            Dismiss(visible[0]);
        int before = visible.Count;
        while (visible.Count < Limit && pending.TryDequeue(out var node))
            visible.Add(new Entry(node, now));
        return visible.Count > before;
    }

    public void Dismiss(Entry entry)
    {
        if (visible.Remove(entry)) entry.Card?.Dispose();
    }

    public void Clear()
    {
        pending.Clear();
        foreach (var entry in visible) entry.Card?.Dispose();
        visible.Clear();
    }
}

internal sealed class AchievementHud(ICoreClientAPI api, Action<Node> open) : HudElement(api)
{
    internal const int Width = 464, Height = 112;
    private const int Gap = 8, Margin = 16;
    private readonly AwardQueue awards = new();
    private AwardQueue.Entry? pressed;
    private (int Width, int Height, float Scale) screen;
    public override bool Focusable => false;
    public override double DrawOrder => 0.8;
    public override double InputOrder => 0.2;

    public void Enqueue(int[] indices)
    {
        awards.Enqueue(indices);
        if (!IsOpened()) TryOpen(false);
    }

    internal static double Fit(int width, int height, float scale) =>
        Math.Min(1, Math.Min(width / (double)(Width + 2 * Margin), height / (double)(AwardQueue.Limit * (Height + Gap) + 2 * Margin)) / scale);

    private static double SlotY(int slot, double fit) => -(Margin + slot * (Height + Gap)) * fit;
    internal static ElementBounds CardBounds(int slot, double fit) =>
        ElementBounds.Fixed(EnumDialogArea.RightBottom, -Margin * fit, SlotY(slot, fit), Width * fit, Height * fit);

    public override void OnRenderGUI(float dt)
    {
        MouseOverCursor = null;
        if (capi.HideGuis) return;
        long now = capi.InWorldEllapsedMilliseconds;
        if (awards.Advance(now))
            capi.Gui.PlaySound(new AssetLocation("sounds/tutorialstepsuccess.ogg"), false, 1f);
        if (awards.Visible.Count == 0)
        {
            TryClose();
            return;
        }

        var current = (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale);
        bool resized = screen != current;
        screen = current;
        double fit = Fit(screen.Width, screen.Height, screen.Scale);
        for (int i = 0; i < awards.Visible.Count; i++)
        {
            var entry = awards.Visible[i];
            if (resized || entry.Card == null)
            {
                entry.Card?.Dispose();
                entry.Card = Compose(entry.Node, fit, i);
            }
            var card = entry.Card;
            double y = SlotY(i, fit);
            if (card.Bounds.fixedY != y)
            {
                card.Bounds.fixedY = y;
                card.Bounds.CalcWorldBounds();
            }
            bool hover = !capi.Input.MouseGrabbed && card.Bounds.PointInside(capi.Input.MouseX, capi.Input.MouseY);
            card.Color.Set(1, 1, 1, entry.Opacity(now));
            card.Render(dt);
            if (hover) MouseOverCursor = "linkselect";
        }
    }

    private GuiComposer Compose(Node node, double fit, int slot)
    {
        var root = CardBounds(slot, fit);
        ElementBounds Panel() => ElementBounds.Fixed(0, 0, Width * fit, Height * fit);
        // Static artwork and text share the overlay texture, including its fade.
        var card = capi.Gui.CreateCompo("vssamod-award-" + node.Id, root)
            .AddGameOverlay(Panel(), GuiStyle.DialogLightBgColor)
            .AddStaticCustomDraw(Panel(), (ctx, _, bounds) =>
            {
                using var image = GuiElement.getImageSurfaceFromAsset(capi,
                    new AssetLocation("vssamod", $"textures/gui/achievements/{node.Id}.png"));
                ctx.Save();
                ctx.Translate(bounds.drawX, bounds.drawY);
                DrawContent(ctx, image, node, bounds.InnerWidth / Width, Lang.Get("vssamod:earned"), Lang.Get("vssamod:view"));
                ctx.Restore();
            }).Compose(false);
        card.Color = new Vec4f(1, 1, 1, 1);
        return card;
    }

    internal static void DrawContent(Context ctx, ImageSurface icon, Node node, double scale, string earned, string view)
    {
        ctx.Save();
        ctx.Scale(scale, scale);
        ctx.Translate(18, 24);
        ctx.Scale(64.0 / icon.Width, 64.0 / icon.Height);
        using var pixels = new SurfacePattern(icon) { Filter = Filter.Nearest };
        ctx.SetSource(pixels);
        ctx.Paint();
        ctx.Restore();

        // Align text to physical pixels and avoid thin strokes on light font presets.
        using var options = new FontOptions { Antialias = Antialias.Gray, HintMetrics = HintMetrics.On, HintStyle = HintStyle.Full };
        ctx.FontOptions = options;
        double left = Math.Round(98 * scale), rightEdge = Math.Round((Width - 16) * scale);
        // The pack uses a separate YaHei Light face that stays thin even with Bold.
        string font = GuiStyle.StandardFontName;
        if (font.Equals("Microsoft YaHei Light", StringComparison.OrdinalIgnoreCase)) font = "Microsoft YaHei";
        ctx.SelectFontFace(font, FontSlant.Normal, FontWeight.Bold);
        void Line(string text, double baseline, double size, string color, bool right = false)
        {
            double fontPixels = Math.Round(size * scale);
            ctx.SetFontSize(fontPixels);
            while (ctx.TextExtents(text).XAdvance > rightEdge - left && fontPixels > 1)
                ctx.SetFontSize(--fontPixels);
            double x = right ? rightEdge - Math.Round(ctx.TextExtents(text).XAdvance) : left;
            double y = Math.Round(baseline * scale);
            // A one-pixel text shadow keeps strokes distinct over bright scenery.
            ctx.SetSourceRGBA(0, 0, 0, .85);
            ctx.MoveTo(x + 1, y + 1);
            ctx.ShowText(text);
            ctx.SetSourceRGBA(ColorUtil.Hex2Doubles(color));
            ctx.MoveTo(x, y);
            ctx.ShowText(text);
        }
        Line(earned, 28, 17, "#FFFFFF");
        Line(view, 28, 17, "#FFF5DE", right: true);
        Line(node.Title, 63, 26, "#FFE299");
        Line(node.Description, 94, 18, "#FFFFFF");
    }

    public override bool ShouldReceiveMouseEvents() => IsOpened() && !capi.HideGuis && !capi.Input.MouseGrabbed;
    private AwardQueue.Entry? At(MouseEvent args)
    {
        foreach (var entry in awards.Visible)
            if (entry.Card?.Bounds.PointInside(args.X, args.Y) == true) return entry;
        return null;
    }
    public override void OnMouseMove(MouseEvent args)
    {
        if (At(args) != null) args.Handled = true;
    }
    public override void OnMouseDown(MouseEvent args)
    {
        if (args.Handled || args.Button != EnumMouseButton.Left) return;
        pressed = At(args);
        if (pressed != null) args.Handled = true;
    }
    public override void OnMouseUp(MouseEvent args)
    {
        if (args.Button != EnumMouseButton.Left) return;
        var entry = pressed;
        pressed = null;
        if (args.Handled || entry == null) return;
        args.Handled = true;
        if (At(args) != entry) return;
        awards.Dismiss(entry);
        open(entry.Node);
    }
    public override void OnGuiClosed()
    {
        pressed = null;
        awards.Clear();
    }
    public override void Dispose()
    {
        awards.Clear();
        base.Dispose();
    }
}
