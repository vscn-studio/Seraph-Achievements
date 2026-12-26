using System.Text.Json;
using System.Text.RegularExpressions;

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
        check(Enumerable.Range(0, 15).All(i => zh.ContainsKey($"stats-label-{i}")), "all statistics labels exist in both locale files");
    }
}
