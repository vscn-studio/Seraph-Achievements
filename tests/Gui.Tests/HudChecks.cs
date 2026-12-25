using Cairo;
using SeraphAchievements;
using Vintagestory.API.Client;
using Vintagestory.API.Config;

internal static class HudChecks
{
    public static void Run(Action<bool,string> check)
    {
        var q = new AwardQueue();
        var initial = new Snapshot { Initial = true, Values = [0, 1, 1, 1] };
        q.Enqueue(ProtoBuf.Serializer.DeepClone(initial).Awards);
        check(!q.Advance(0) && q.Visible.Count == 0, "progress sync is silent");
        initial.Awards = [1];
        q.Enqueue(ProtoBuf.Serializer.DeepClone(initial).Awards);
        check(q.Advance(10) && q.Visible.Single().Node.Id == "knife", "new join award without replaying flint");
        q.Enqueue([-1, 2, 3, 4, 5, 6, Catalog.All.Length]);
        check(q.Advance(100) && q.Visible.Count == 3, "three cards, one sound for a batch");
        check(!q.Advance(200), "no repeated sound");
        check(q.Visible[0].Opacity(2510) == 1 && q.Visible[0].Opacity(2760) == .5f, "fade during last half second");
        check(q.Advance(3010) && q.Visible.Select(e => e.Node.Index).SequenceEqual([2, 3, 4]), "oldest expires first");
        check(q.Visible[2].Opacity(3010) == 1, "queued card gets its full lifetime");
        q.Dismiss(q.Visible[1]);
        check(q.Advance(3020) && q.Visible.Select(e => e.Node.Index).SequenceEqual([2, 4, 5]), "click frees a slot");
        check(q.Advance(3100) && q.Visible.Select(e => e.Node.Index).SequenceEqual([4, 5, 6]), "FIFO overflow");
        check(!q.Advance(6100) && q.Visible.Count == 0, "all cards gone at three seconds");
        q.Enqueue([1,2,3,4]);
        q.Advance(6200);
        q.Clear();
        check(!q.Advance(6300) && q.Visible.Count == 0, "world unload clears waiting and visible awards");

        foreach (var (w,h,scale) in new[] { (1920,1080,1f), (1366,768,1.5f), (800,600,2f), (640,480,2.5f) })
        {
            RuntimeEnv.GUIScale = scale;
            var screen = ElementBounds.Fixed(0, 0, w / scale, h / scale).WithParent(ElementBounds.Empty);
            screen.CalcWorldBounds();
            double bottom = h;
            for (int i = 0; i < 3; i++)
            {
                var b = AchievementHud.CardBounds(i, AchievementHud.Fit(w,h,scale)).WithParent(screen);
                b.CalcWorldBounds();
                check(b.absX >= 0 && b.absY >= 0 && b.absX + b.OuterWidth <= w && b.absY + b.OuterHeight < bottom, "stack fits viewport");
                check(b.PointInside(b.absX + 1, b.absY + 1) && !b.PointInside(b.absX - 1, b.absY + 1), "hit area");
                bottom = b.absY;
            }
        }
    }

    // Run with --preview from the project root. Uses the same Cairo painter as the HUD.
    public static void Preview()
    {
        RuntimeEnv.GUIScale = 1;
        GuiStyle.StandardFontName = "Microsoft YaHei Light";
        const int w = AchievementHud.Width, h = AchievementHud.Height;
        using var image = new ImageSurface(Format.Argb32, w + 32, 3 * (h + 8) + 24);
        using var ctx = new Context(image);
        var root = ElementBounds.Fixed(0, 0, image.Width, image.Height).WithParent(ElementBounds.Empty);
        root.IsDrawingSurface = true;
        root.CalcWorldBounds();
        int y = 16;
        foreach (string id in new[] { "raildriver", "vsinstrumentsreduxexpansionc", "flint" })
        {
            var node = Catalog.All.Single(n => n.Id == id);
            var bounds = ElementBounds.Fixed(16, y, w, h).WithParent(root);
            using var bg = new GuiElementGameOverlay(null!, bounds, GuiStyle.DialogLightBgColor);
            bg.ComposeElements(ctx, image);
            using var icon = new ImageSurface($"assets/vssamod/textures/gui/achievements/{id}.png");
            ctx.Save();
            ctx.Translate(bounds.drawX, bounds.drawY);
            AchievementHud.DrawContent(ctx, icon, node, 1, "成就达成", "点击查看 ›");
            ctx.Restore();
            y += h + 8;
        }
        Directory.CreateDirectory("artifacts");
        image.WriteToPng("artifacts/achievement-hud.png");
    }
}
