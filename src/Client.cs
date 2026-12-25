using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace SeraphAchievements;

public sealed class AchievementClient : ModSystem
{
    internal const string Key = "vssamod-tree";
    private ICoreClientAPI api = null!;
    private IClientNetworkChannel channel = null!;
    private TreeDialog? dialog;
    private readonly Dictionary<int,int> values = [];
    private readonly HashSet<string> sent = [];
    private readonly DiscoverySounds sounds = new();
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
        dialog?.Refresh();
        if (packet.Initial && dialog?.IsOpened() == true) OpenEvents();
    }
    private bool Toggle(KeyCombination keys)
    {
        // Let the native text input receive L when a mod name is being typed.
        if (dialog?.SearchFocused == true) return false;
        dialog ??= new TreeDialog(api, values, Report);
        if (dialog.IsOpened()) return dialog.TryClose();
        if (!TryOpenFromHotkey(dialog, keys)) return false;
        OpenEvents();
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
        sounds.Enqueue(code);
        if (code?.StartsWith("lore-", StringComparison.Ordinal) == true) Once("lore");
    }
    private void Tick(float dt)
    {
        if (sounds.ShouldPlay(api.InWorldEllapsedMilliseconds))
        {
            api.Gui.PlaySound("effect/deepbell", randomizePitch: false, volume: 0.5f);
            api.Gui.PlaySound("effect/writing", randomizePitch: true, volume: 0.5f);
        }
        if (!api.PlayerReadyFired || !channel.Connected || api.World.Player?.Entity == null) return;
        if (!synced)
        {
            if (retry++ % 10 == 0)
            {
                var installed = Catalog.ClientMods.Where(api.ModLoader.IsModEnabled).ToArray();
                var shown = Catalog.All.Where(n => n.Enabled(_ => false, installed.Contains, api.World.Config.GetAsBool("loreContent", true)))
                    .Select(n => n.Index).ToArray();
                channel.SendPacket(new Activity { Kind = "join", Mods = installed, Enabled = shown });
            }
            return;
        }
        var p = api.World.Player;
        bool book = false, stats = false;
        foreach (var gui in api.Gui.OpenedGuis)
        {
            book |= gui.ToggleKeyCombinationCode == "handbook";
            stats |= gui.ToggleKeyCombinationCode == "characterdialog";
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
        api.Event.InGameDiscovery -= Discovery;
        api.Event.UnregisterGameTickListener(tick);
        dialog?.TryClose();
        dialog?.Dispose();
    }
}

internal sealed class DiscoverySounds
{
    // The native HUD queues all discoveries for six seconds each, including vanilla lore.
    private const int BannerDurationMs = 6000;
    private readonly Queue<bool> banners = new();
    private long nextBannerMs;

    public void Enqueue(string? code) =>
        banners.Enqueue(code?.StartsWith(Catalog.DiscoveryPrefix, StringComparison.Ordinal) == true);

    public bool ShouldPlay(long nowMs)
    {
        if (nowMs < nextBannerMs || !banners.TryDequeue(out bool achievement)) return false;
        nextBannerMs = nowMs + BannerDurationMs;
        return achievement;
    }
}
