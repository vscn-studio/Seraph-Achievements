using System.Reflection;
using System.Text.Json;
using Cairo;
using SeraphAchievements;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

internal static class ChatChecks
{
    public static void Preview(Action<bool, string> check)
    {
        check(AchievementChat.Links([]) == null && AchievementChat.Links([-1, Catalog.All.Length]) == null,
            "empty sync or invalid indices do not send chat");
        check(AchievementChat.Resolve("vssttmod://flint") == null && AchievementChat.Resolve("vssamod://missing") == null,
            "ignore foreign and unknown links");
        RuntimeEnv.GUIScale = 1;
        var api = DispatchProxy.Create<ICoreClientAPI, ChatClient>();
        var clicked = new List<Node?>();
        api.LinkProtocols[AchievementChat.Protocol] = link => clicked.Add(AchievementChat.Resolve(link.Href));
        foreach (var locale in new[] { "zh-cn", "en" })
        {
            Lang.AvailableLanguages[locale] = new TranslationService(locale, null);
            Lang.ChangeLanguage(locale);
            using var lang = JsonDocument.Parse(File.ReadAllText($"assets/vssamod/lang/{locale}.json"));
            string template = lang.RootElement.GetProperty("chat").GetString()!;
            string separator = lang.RootElement.GetProperty("chat-separator").GetString()!;
            string prefix = string.Concat(VtmlUtil.Richtextify(api, template.Replace("{0}", ""), CairoFont.WhiteSmallText())
                .Cast<RichTextComponent>().Select(p => p.DisplayText));
            foreach (var batch in Catalog.All.Chunk(3).Append([Catalog.All[^1]]))
            {
                clicked.Clear();
                string text = string.Format(template, AchievementChat.Links(batch.Select(n => n.Index).ToArray(), separator));
                var parts = VtmlUtil.Richtextify(api, text, CairoFont.WhiteSmallText()).Cast<RichTextComponent>().ToArray();
                string displayed = string.Concat(parts.Select(p => p.DisplayText));
                string expected = prefix + string.Join(separator.Trim(), batch.Select(n => n.Title));
                check(displayed == expected,
                    "chat displays only label, status and titles");
                if (batch[0].Index == 0) NativeLayout(api, text, locale);
                foreach (var link in parts.OfType<LinkTextComponent>()) link.Trigger();
                check(clicked.SequenceEqual(batch), "chat links resolve to the correct awards in order");
                if (batch[0].Index == 0 && locale == "zh-cn") Draw(parts);
                foreach (var part in parts) part.Dispose();
            }
        }
    }

    private static void NativeLayout(ICoreClientAPI api, string text, string locale)
    {
        foreach (string fontName in new[] { "Microsoft YaHei", "SimSun", "KaiTi", "SimHei", "DengXian", "Noto Sans SC" })
        foreach ((float scale, int width) in new[] { (1f, 500), (1.5f, 240), (2f, 300) })
        {
            RuntimeEnv.GUIScale = scale;
            var font = CairoFont.WhiteDetailText().WithFont(fontName).WithFontSize(17);
            var parts = VtmlUtil.Richtextify(api, text, font).Cast<RichTextComponent>().ToArray();
            var bounds = ElementBounds.Fixed(0, 0, width, 1);
            bounds.ParentBounds = ElementBounds.Empty;
            using var rich = new GuiElementRichtext(api, parts, bounds);
            rich.CalcHeightAndPositions();
            double right = 0, y = -1;
            foreach (var part in parts)
            foreach (var line in part.Lines.Where(line => line.Text.Length > 0))
            {
                var ink = part.Font.GetTextExtents(line.Text);
                double left = line.Bounds.X + ink.XBearing;
                if (y == line.Bounds.Y && left - right < 1)
                    throw new Exception($"Chat collision {locale} {fontName} {scale}x {line.Text} gap {left - right}");
                right = left + ink.Width;
                y = line.Bounds.Y;
            }
            foreach (var part in parts) part.Dispose();
        }
        RuntimeEnv.GUIScale = 1;
    }

    private static void Draw(RichTextComponent[] parts)
    {
        using var image = new ImageSurface(Format.Argb32, 480, 52);
        using var ctx = new Context(image);
        ctx.SetSourceRGB(.115, .105, .09);
        ctx.Paint();
        ctx.SelectFontFace("Microsoft YaHei", FontSlant.Normal, FontWeight.Normal);
        ctx.SetFontSize(19);
        double x = 10;
        foreach (var part in parts)
        {
            var rgb = part.Font.Color;
            ctx.SetSourceRGB(rgb[0], rgb[1], rgb[2]);
            ctx.MoveTo(x, 33);
            ctx.ShowText(part.DisplayText);
            double width = ctx.TextExtents(part.DisplayText).XAdvance;
            if (part is LinkTextComponent)
            {
                ctx.Rectangle(x, 37, width, 1);
                ctx.Fill();
            }
            x += width;
        }
        image.WriteToPng("artifacts/achievement-chat.png");
    }

    public class ChatClient : DispatchProxy
    {
        private readonly Dictionary<string, Action<LinkTextComponent>> protocols = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method?.Name == "get_LinkProtocols" ? protocols : null;
    }
}
