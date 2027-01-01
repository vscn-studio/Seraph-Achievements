using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace SeraphAchievements;

internal static class AchievementText
{
    public static string Title(Node n) => Lang.Get($"vssamod:achievement-{n.Id}-title");
    public static string Condition(Node n) => Lang.Get($"vssamod:achievement-{n.Id}-condition");
    public static string Flavor(Node n) => Lang.Get($"vssamod:achievement-{n.Id}-flavor");
    public static string Chapter(Node n) => Lang.Get("vssamod:chapter-" + n.ChapterId);
    public static string Branch(Node n) => Lang.Get("vssamod:branch-" + n.BranchId);
    public static string Source(Node n, string? modName)
    {
        if (n.Gate is "" or "!lore") return Lang.Get("vssamod:source-base");
        string key = "vssamod:source-mod-" + n.Mod;
        return Lang.HasTranslation(key, false, false) ? Lang.Get(key) : modName ?? n.Mod;
    }

    // Search the English translation alongside the original Chinese catalog in either locale.
    public static string EnglishSearchText(Node n) => string.Join(" ",
        Lang.GetL("en", $"vssamod:achievement-{n.Id}-title"),
        Lang.GetL("en", $"vssamod:achievement-{n.Id}-condition"),
        Lang.GetL("en", $"vssamod:achievement-{n.Id}-flavor"),
        Lang.GetL("en", "vssamod:chapter-" + n.ChapterId),
        Lang.GetL("en", "vssamod:branch-" + n.BranchId));
}

internal static class AchievementChat
{
    public const string Protocol = "vssamod";
    private const string Prefix = Protocol + "://";

    public static string? Links(int[] awards, string separator = " 、 ")
    {
        if (awards.Length == 0) return null;
        var links = new List<string>(awards.Length);
        foreach (int index in awards)
        {
            if ((uint)index >= Catalog.All.Length) continue;
            var node = Catalog.All[index];
            string title = AchievementText.Title(node).Replace("<", "&lt;").Replace(">", "&gt;");
            links.Add($"<a href=\"{Prefix}{node.Id}\">{title}</a>");
        }
        return links.Count == 0 ? null : string.Join(separator, links);
    }

    public static Node? Resolve(string? href)
    {
        if (href == null || !href.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        string id = href[Prefix.Length..];
        return Array.Find(Catalog.All, n => n.Id == id);
    }
}

public sealed class AchievementClient : ModSystem
{
    internal const string Key = "vssamod-tree";
    private ICoreClientAPI api = null!;
    private AchievementItems items = null!;
    private IClientNetworkChannel channel = null!;
    private TreeDialog? dialog;
    private StatisticsDialog? statistics;
    private int[] lifetimeStats = new int[LifetimeStats.BaseCount];
    private string[] statKeys = [];
    private readonly Dictionary<int,int> values = [];
    private readonly HashSet<string> sent = [];
    private Node[] aimGoals = [];
    private Block? lastBlock;
    private long nextBlockCheck;
    private ModSystemTutorial? tutorials;
    private bool checkFirstSteps, checkFieldCourse;
    private long nextTutorialCheck;
    private AchievementHud? hud;
    private bool synced, reading, character, blueprintOpen, techOpen;
    private long tick, lastEntity, lastReport;
    private int retry;
    private TagSetFast animals;
    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;
    public override void StartClientSide(ICoreClientAPI client)
    {
        api = client;
        items = new AchievementItems(client);
        channel = api.Network.RegisterChannel("vssamod").RegisterMessageType<Activity>()
            .RegisterMessageType<Snapshot>().SetMessageHandler<Snapshot>(Receive);
        // A world reload keeps the hotkey table alive while mod systems are rebuilt.
        // Re-registering with RegisterHotKeyFirst would throw on the second world.
        if (api.Input.GetHotKeyByCode(Key) == null)
            api.Input.RegisterHotKeyFirst(Key, Lang.Get("vssamod:hotkey"), GlKeys.L, HotkeyType.GUIOrOtherControls);
        api.Input.SetHotKeyHandler(Key, Toggle);
        if (api.ModLoader.IsModEnabled("vsslssmoddebug"))
            api.Input.AddHotkeyListener((code, _) =>
            {
                if (code == "vsslssmod-debug") Once("diagnostics");
            });
        api.RegisterLinkProtocol(AchievementChat.Protocol, OpenChatLink);
        api.Event.InGameDiscovery += Discovery;
        tick = api.Event.RegisterGameTickListener(Tick, 200);
    }
    private void Receive(Snapshot packet)
    {
        if (packet.Initial)
        {
            values.Clear();
            statKeys = packet.StatKeys;
            synced = true;
            api.EntityTagRegistry.TryCreateTagSetAndLogIssues(out animals, new[] { "animal" }.AsSpan());
        }
        for (int i = 0; i + 1 < packet.Values.Length; i += 2)
            values[packet.Values[i]] = packet.Values[i + 1];
        if (packet.Initial)
        {
            var pending = Catalog.All.Where(n => values.TryGetValue(n.Index, out int value) && value < n.Goal);
            aimGoals = pending.Where(n => n.Action == "aim").ToArray();
            checkFirstSteps = pending.Any(n => n.Id == "firststeps");
            checkFieldCourse = pending.Any(n => n.Id == "fieldcourse");
            if (checkFirstSteps || checkFieldCourse)
                tutorials = api.ModLoader.GetModSystem<ModSystemTutorial>();
        }
        if (packet.Stats.Length == LifetimeStats.BaseCount + statKeys.Length)
        {
            lifetimeStats = packet.Stats;
            statistics?.SetStatistics(lifetimeStats, statKeys);
        }
        if (packet.Initial || packet.Values.Length > 0) dialog?.Refresh();
        if (AchievementChat.Links(packet.Awards, Lang.Get("vssamod:chat-separator")) is { } links)
        {
            api.ShowChatMessage(Lang.Get("vssamod:chat", links));
            hud ??= new AchievementHud(api, items, ShowAward);
            hud.Enqueue(packet.Awards);
        }
        if (packet.Initial && dialog?.IsOpened() == true) OpenEvents();
    }
    private void OpenChatLink(LinkTextComponent link)
    {
        if (api.World?.Player != null && AchievementChat.Resolve(link.Href) is { } node)
            ShowAward(node);
    }
    private void ShowAward(Node node)
    {
        if (!values.ContainsKey(node.Index)) return;
        EnsureDialogs();
        if (OpenWindows() && dialog!.Reveal(node))
        {
            if (Lang.CurrentLocale == "zh-cn") Once("chinese");
            Report("detail");
        }
    }
    private bool Toggle(KeyCombination keys)
    {
        // Let the native text input receive L when a mod name is being typed.
        if (dialog?.SearchFocused == true) return false;
        EnsureDialogs();
        if (dialog!.IsOpened() || statistics!.IsOpened())
        {
            dialog.TryClose();
            statistics!.TryClose();
            return true;
        }
        if (!statistics.TryOpen()) return false;
        if (!TryOpenFromHotkey(dialog, keys))
        {
            statistics.TryClose();
            return false;
        }
        OpenEvents();
        return true;
    }
    private void EnsureDialogs()
    {
        statistics ??= new StatisticsDialog(api, () => dialog?.TryClose());
        statistics.SetStatistics(lifetimeStats, statKeys);
        dialog ??= new TreeDialog(api, items, values, Report, () => statistics?.TryClose());
    }
    private bool OpenWindows()
    {
        if (!statistics!.IsOpened() && !statistics.TryOpen()) return false;
        if (!dialog!.IsOpened() && !dialog.TryOpen())
        {
            statistics.TryClose();
            return false;
        }
        return true;
    }
    internal static bool TryOpenFromHotkey(GuiDialog target, KeyCombination keys)
    {
        if (!target.TryOpen()) return false;
        // KeyDown opens the dialog before the same keystroke emits KeyPress.
        // Use the native one-event guard so the opening key cannot enter the search.
        target.ignoreNextKeyPress = !keys.Alt && !keys.Ctrl &&
            !string.IsNullOrWhiteSpace(GlKeyNames.GetPrintableChar(keys.KeyCode));
        return true;
    }
    private void OpenEvents()
    {
        if (Lang.CurrentLocale == "zh-cn") Once("chinese");
        var key = api.Input.GetHotKeyByCode(Key).CurrentMapping;
        if (key.KeyCode != (int)GlKeys.L || key.Alt || key.Shift || key.Ctrl) Once("rebind");
    }
    private void Report(string kind)
    {
        if (synced) channel.SendPacket(new Activity { Kind = kind });
    }
    private void Once(string kind)
    {
        if (synced && sent.Add(kind)) Report(kind);
    }
    private void Discovery(object sender, string code, string text)
    {
        if (code?.StartsWith("lore-", StringComparison.Ordinal) == true)
        {
            // The journal emits a discovery only for new chapters. Several can share a lore code.
            Report("lore");
            Report("statlore");
        }
    }
    private void Tick(float dt)
    {
        if (!api.PlayerReadyFired || !channel.Connected || api.World.Player?.Entity == null) return;
        if (!synced)
        {
            if (retry++ % 10 == 0)
            {
                var installed = Catalog.ClientMods.Where(api.ModLoader.IsModEnabled).ToArray();
                channel.SendPacket(new Activity { Kind = "join", Mods = installed });
            }
            return;
        }
        var p = api.World.Player;
        if (tutorials != null && api.ElapsedMilliseconds >= nextTutorialCheck)
        {
            nextTutorialCheck = api.ElapsedMilliseconds + 1000;
            CheckTutorials(tutorials);
        }
        bool book = false, stats = false, blueprint = false, tech = false;
        foreach (var gui in api.Gui.OpenedGuis)
        {
            var key = gui.ToggleKeyCombinationCode;
            book |= key == "handbook";
            stats |= key == "characterdialog";
            tech |= key == "vssttmod-opentree";
            // These optional dialogs have no dedicated toggle key code.
            switch (gui.GetType().FullName)
            {
                case "CookUi.RecipeWindow":
                    Once("cookui");
                    break;
                case "SeraphCivilizationSimulation.CivilizationCoreHud":
                    // The slot stays visible. Only the expanded menu accepts keyboard events.
                    if (gui.ShouldReceiveKeyboardEvents()) Once("civilization");
                    break;
                case "Buildwright.Client.BuildwrightWorkspaceDialog":
                    blueprint = true;
                    break;
                case "IntegratedModManager.ModSelector.GuiDialogModSelector":
                case "IntegratedModManager.ModSelector.GuiDialogModManager":
                    Once("modmanager");
                    break;
            }
        }
        if (blueprint && !blueprintOpen) Report("blueprint");
        if (tech && !techOpen) Report("techtree");
        blueprintOpen = blueprint;
        techOpen = tech;
        if (book && !reading)
        {
            Once("handbook");
            Report("read");
            if (p.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible.Tool != null) Once("study");
        }
        if (stats && !character) Once("character");
        reading = book;
        character = stats;
        ObserveBlock(p.CurrentBlockSelection);
        var target = p.CurrentEntitySelection?.Entity;
        if (target == null) { lastEntity = 0; return; }
        if (target.Tags.Overlaps(animals) && p.Entity.Pos.SquareDistanceTo(target.Pos) <= 36) Once("animal");
        if (target.EntityId != lastEntity || api.World.ElapsedMilliseconds - lastReport >= 1000)
        {
            lastEntity = target.EntityId;
            lastReport = api.World.ElapsedMilliseconds;
            channel.SendPacket(new Activity { Kind = "look", Target = lastEntity });
        }
    }
    private void CheckTutorials(ModSystemTutorial system)
    {
        if (checkFirstSteps && system.Tutorials.TryGetValue("firststeps", out var first) && first.Complete)
        {
            Report("firststeps");
            checkFirstSteps = false;
        }
        if (checkFieldCourse && system.Tutorials.Any(entry =>
            entry.Key.StartsWith("seraph-", StringComparison.Ordinal) && entry.Value.Complete))
        {
            Report("fieldcourse");
            checkFieldCourse = false;
        }
        if (!checkFirstSteps && !checkFieldCourse) tutorials = null;
    }
    private void ObserveBlock(BlockSelection? selection)
    {
        var block = selection?.Block;
        if (block == lastBlock && api.ElapsedMilliseconds < nextBlockCheck) return;
        lastBlock = block;
        nextBlockCheck = api.ElapsedMilliseconds + 1000;
        if (block?.Code is not { } code || selection?.Position == null) return;
        if (code.Domain == "game" && code.Path.StartsWith("ore-")) Once("ore");
        string? name = null;
        foreach (var goal in aimGoals)
        {
            if (values[goal.Index] >= goal.Goal || !goal.Matches(name ??= code.ToString())) continue;
            channel.SendPacket(new Activity { Kind = "aim", Target = block.Id, Position = selection.Position.Copy() });
            break;
        }
    }
    public override void Dispose()
    {
        if (api == null) return;
        synced = false;
        if (api.LinkProtocols.TryGetValue(AchievementChat.Protocol, out var handler) && handler == OpenChatLink)
            api.LinkProtocols.Remove(AchievementChat.Protocol);
        api.Event.InGameDiscovery -= Discovery;
        api.Event.UnregisterGameTickListener(tick);
        hud?.TryClose();
        hud?.Dispose();
        dialog?.TryClose();
        dialog?.Dispose();
        statistics?.TryClose();
        statistics?.Dispose();
    }
}
