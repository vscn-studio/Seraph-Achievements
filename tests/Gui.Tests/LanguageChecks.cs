using System.Text.Json;
using System.Text.RegularExpressions;
using SeraphAchievements;
using Vintagestory.API.Config;

internal static class LanguageChecks
{
    public static void Run(Action<bool, string> check)
    {
        using var chinese = JsonDocument.Parse(File.ReadAllText("assets/vssamod/lang/zh-cn.json"));
        using var english = JsonDocument.Parse(File.ReadAllText("assets/vssamod/lang/en.json"));
        var zh = chinese.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString());
        var en = english.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString());
        check(zh.Keys.ToHashSet().SetEquals(en.Keys), "Chinese and English language files have matching keys");
        check(zh.Values.Concat(en.Values).All(value => !string.IsNullOrWhiteSpace(value)), "language values are not empty");

        var referenced = Directory.GetFiles("src", "*.cs")
            .SelectMany(path => Regex.Matches(File.ReadAllText(path), "Lang\\.Get\\(\\$?\\\"vssamod:([a-z][a-z0-9-]*)")
                .Select(match => match.Groups[1].Value)).ToHashSet();
        referenced.RemoveWhere(key => key.EndsWith('-'));
        check(referenced.IsSubsetOf(zh.Keys), "every source language key exists in both locale files");
        check(Enumerable.Range(0, LifetimeStats.BaseCount).All(i => zh.ContainsKey($"stats-label-{i}")), "base statistics labels");
        foreach (var rule in StatRule.All)
            check(zh.ContainsKey("stats-label-" + rule.Id) && zh.ContainsKey("stats-group-" + rule.Group), "stat label and group " + rule.Id);
        check(string.Format(zh["stats-value-0"]!, 2, 5) == "2 小时 5 分" &&
            string.Format(en["stats-value-0"]!, 2, 5) == "2 h 5 min", "time displays hours and minutes only");
        check(!en.Values.Any(value => Regex.IsMatch(value!, @"[\u3400-\u9fff]")), "no Chinese in the English locale");
        check(en.Keys.Count(k => k.StartsWith("chapter-")) == 13 && en.Keys.Count(k => k.StartsWith("branch-")) == 80,
            "all chapter and branch names translated");

        // Initialize the native translation service without a running game or asset manager.
        var temp = Directory.CreateTempSubdirectory("vssamod-lang-");
        try
        {
            var folder = temp.CreateSubdirectory("game/lang");
            foreach (var (locale, entries) in new[] { ("en", en), ("zh-cn", zh) })
            {
                var service = new TranslationService(locale, null);
                File.WriteAllText(Path.Combine(folder.FullName, locale + ".json"),
                    JsonSerializer.Serialize(entries.ToDictionary(e => "vssamod:" + e.Key, e => e.Value)));
                service.PreLoad(temp.FullName);
                Lang.AvailableLanguages[locale] = service;
            }
        }
        finally { temp.Delete(recursive: true); }
        foreach (string locale in new[] { "en", "zh-cn" })
        {
            Lang.ChangeLanguage(locale);
            var entries = locale == "en" ? en : zh;
            var titles = new HashSet<string>();
            foreach (var n in Catalog.All)
            {
                string title = AchievementText.Title(n);
                check(titles.Add(title) && title == entries[$"achievement-{n.Id}-title"], "unique localized title " + n.Id);
                check(AchievementText.Condition(n) == entries[$"achievement-{n.Id}-condition"] &&
                    AchievementText.Flavor(n) == entries[$"achievement-{n.Id}-flavor"], "localized details " + n.Id);
                check(AchievementText.Chapter(n) == entries["chapter-" + n.ChapterId] &&
                    AchievementText.Branch(n) == entries["branch-" + n.BranchId], "localized sections " + n.Id);
                check(zh[$"achievement-{n.Id}-title"] == n.Title && zh[$"achievement-{n.Id}-condition"] == n.Description &&
                    zh[$"achievement-{n.Id}-flavor"] == n.Flavor && zh["chapter-" + n.ChapterId] == n.Chapter &&
                    zh["branch-" + n.BranchId] == n.Branch, "Chinese catalog preserved " + n.Id);
                check(AchievementChat.Links([n.Index]) == $"<a href=\"vssamod://{n.Id}\">{title}</a>", "localized link " + n.Id);
                check(AchievementSearch.Matches(n, title, n.Mod, AchievementText.EnglishSearchText(n)), "localized search " + n.Id);
            }
            var first = Catalog.All[0];
            check(AchievementSearch.Matches(first, "Wild flakes SHARP edge 燧石", "", AchievementText.EnglishSearchText(first)),
                "mixed-language search finds chapters, branches, titles, flavor and conditions");
            check(AchievementText.Source(Catalog.All.First(n => n.Id == "vssttmod"), "炽天使：科技树") ==
                entries["source-mod-vssttmod"], "Chinese mod name translated");
            check(AchievementText.Source(Catalog.All.First(n => n.Id == "carryon"), "Carry On") == "Carry On", "use installed mod name");
        }
    }
}
