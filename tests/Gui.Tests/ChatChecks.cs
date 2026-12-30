using System.Reflection;
using System.Text.Json;
using SeraphAchievements;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

internal static class ChatChecks
{
    public static void Run(Action<bool, string> check)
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
                string expected = prefix + string.Join(separator.Trim(), batch.Select(n =>
                    lang.RootElement.GetProperty($"achievement-{n.Id}-title").GetString()));
                check(displayed == expected,
                    "chat displays only label, status and titles");
                if (batch[0].Index == 0) NativeLayout(api, text, locale);
                foreach (var link in parts.OfType<LinkTextComponent>()) link.Trigger();
                check(clicked.SequenceEqual(batch), "chat links resolve to the correct awards in order");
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

    public class ChatClient : DispatchProxy
    {
        private readonly Dictionary<string, Action<LinkTextComponent>> protocols = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method?.Name == "get_LinkProtocols" ? protocols : null;
    }
}
