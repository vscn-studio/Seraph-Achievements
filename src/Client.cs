using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace SeraphAchievements;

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
            string title = node.Title.Replace("<", "&lt;").Replace(">", "&gt;");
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
    private IClientNetworkChannel channel = null!;
    private TreeDialog? dialog;
    private StatisticsDialog? statistics;
    private int[] lifetimeStats = new int[LifetimeStats.Count];
    private readonly Dictionary<int,int> values = [];
    private readonly HashSet<string> sent = [];
    private AchievementHud? hud;
    private bool synced, reading, character;
    private long tick, lastEntity, lastReport;
    private int retry;
    private TagSetFast animals;
    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;
    public override void StartClientSide(ICoreClientAPI client)
    {
        api = client;
        channel = api.Network.RegisterChannel("vssamod").RegisterMessageType<Activity>()
            .RegisterMessageType<Snapshot>().SetMessageHandler<Snapshot>(Receive);
        // A world reload keeps the hotkey table alive while mod systems are rebuilt.
        // Re-registering with RegisterHotKeyFirst would throw on the second world.
        if (api.Input.GetHotKeyByCode(Key) == null)
            api.Input.RegisterHotKeyFirst(Key, Lang.Get("vssamod:hotkey"), GlKeys.L, HotkeyType.GUIOrOtherControls);
        api.Input.SetHotKeyHandler(Key, Toggle);
        api.RegisterLinkProtocol(AchievementChat.Protocol, OpenChatLink);
        api.Event.InGameDiscovery += Discovery;
        tick = api.Event.RegisterGameTickListener(Tick, 200);
    }
    private void Receive(Snapshot packet)
    {
        if (packet.Initial)
        {
            values.Clear();
            synced = true;
            api.EntityTagRegistry.TryCreateTagSetAndLogIssues(out animals, new[] { "animal" }.AsSpan());
        }
        for (int i = 0; i + 1 < packet.Values.Length; i += 2)
            values[packet.Values[i]] = packet.Values[i + 1];
        if (packet.Stats.Length == LifetimeStats.Count)
        {
            lifetimeStats = (int[])packet.Stats.Clone();
            statistics?.SetStatistics(lifetimeStats);
        }
        dialog?.Refresh();
        if (AchievementChat.Links(packet.Awards, Lang.Get("vssamod:chat-separator")) is { } links)
        {
            api.ShowChatMessage(Lang.Get("vssamod:chat", links));
            hud ??= new AchievementHud(api, ShowAward);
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
        statistics.SetStatistics(lifetimeStats);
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
        dialog ??= new TreeDialog(api, values, Report, () => statistics?.TryClose());
    }
    private bool OpenWindows()
    {
        if (!statistics!.IsOpened() && !statistics.TryOpen()) return false;
        statistics.SetStatistics(lifetimeStats);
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
            Once("lore");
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
        bool book = false, stats = false;
        foreach (var gui in api.Gui.OpenedGuis)
        {
            var key = gui.ToggleKeyCombinationCode;
            book |= key == "handbook";
            stats |= key == "characterdialog";
            if (key == "vssttmod-opentree") Once("techtree");
            // These optional dialogs have no dedicated toggle key code.
            switch (gui.GetType().FullName)
            {
                case "Buildwright.Client.BuildwrightWorkspaceDialog":
                    Once("blueprint");
                    break;
                case "IntegratedModManager.ModSelector.GuiDialogModSelector":
                case "IntegratedModManager.ModSelector.GuiDialogModManager":
                    Once("modmanager");
                    break;
            }
        }
        if (book && !reading)
        {
            Once("handbook");
            Report("read");
            if (p.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible.Tool != null) Once("study");
        }
        if (stats && !character) Once("character");
        if (book && !reading) Once("detail");
        reading = book;
        character = stats;
        if (p.CurrentBlockSelection?.Block?.Code is { Domain: "game" } block && block.Path.StartsWith("ore-")) Once("ore");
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
    public override void Dispose()
    {
        if (api == null) return;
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
