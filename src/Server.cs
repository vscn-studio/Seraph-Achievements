using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphAchievements;

public sealed class AchievementServer : ModSystem
{
    private const string Key = "vssamod:journal";
    private sealed class Session(IServerPlayer player, Progress progress, StatTracker tracker)
    {
        public readonly IServerPlayer Player = player;
        public readonly Progress Book = progress;
        public LifetimeStats Stats = new();
        public readonly StatTracker Tracker = tracker;
        public bool StatsDirty;
        public readonly Dictionary<string, int> Items = [];
        public EntityPos? Last;
        public EntityPos? LastMounted;
        public BlockSelection? TorchSelection;
        public AssetLocation? TorchCode;
        public double Walk, Swim;
        public double RideDistance;
        public int? LastDay;
        public bool Dirty = true;
        public double SurvivalSeconds;
    }
    private readonly Dictionary<string, Session> sessions = [];
    private readonly HashSet<string> ready = [];
    private ICoreServerAPI api = null!;
    private IServerNetworkChannel channel = null!;
    private long tick;
    private int cycle;
    private bool smokeWarning;
    private Dictionary<string, LifetimeStats> lifetime = [];
    private StatRule[]? registeredStats;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;
    public override void StartServerSide(ICoreServerAPI server)
    {
        api = server;
        lifetime = api.LoadModConfig<Dictionary<string, LifetimeStats>>("vssamod-lifetime-stats.json") ?? [];
        foreach (var entry in lifetime.Values)
            if (entry.Values.Length != LifetimeStats.BaseCount)
            {
                var migrated = new int[LifetimeStats.BaseCount];
                Array.Copy(entry.Values, migrated, Math.Min(entry.Values.Length, migrated.Length));
                entry.Values = migrated;
            }
        channel = api.Network.RegisterChannel("vssamod").RegisterMessageType<Activity>()
            .RegisterMessageType<Snapshot>().SetMessageHandler<Activity>(Receive);
        api.Event.PlayerReady += Ready;
        api.Event.PlayerDisconnect += Leave;
        api.Event.PlayerRespawn += Respawn;
        api.Event.GameWorldSave += WorldSave;
        api.Event.DidPlaceBlock += Place;
        api.Event.DidBreakBlock += Break;
        if (api.ModLoader.IsModEnabled("clickuptorches")) api.Event.CanUseBlock += BeforeUse;
        api.Event.DidUseBlock += Use;
        api.Event.OnEntityDeath += Death;
        api.Event.EntityMounted += Mount;
        api.Event.EntityUnmounted += Dismount;
        tick = api.Event.RegisterGameTickListener(Tick, 500);
    }
    private void Ready(IServerPlayer p) => ready.Add(p.PlayerUID);
    private void Receive(IServerPlayer p, Activity packet)
    {
        // The client can send its first join packet in the same tick as PlayerReady.
        // The entity check is sufficient and avoids losing the one-time handshake.
        if (p.Entity == null) return;
        if (packet.Kind == "join")
        {
            if (!sessions.TryGetValue(p.PlayerUID, out var session))
            {
                var mods = Catalog.ClientMods.Intersect(packet.Mods ?? []).ToHashSet();
                bool lore = api.World.Config.GetAsBool("loreContent", true);
                var data = Journal.Read(p.GetModdata(Key));
                // Earlier SLSS releases have the same mod ID but no timber machinery.
                bool timber = api.World.GetBlock(new AssetLocation("vsslssmod:timberframe-feedrack")) is { IsMissing: false };
                var book = new Progress(data, Catalog.All.Where(n => n.Enabled(api.ModLoader.IsModEnabled, mods.Contains, lore, timber)));
                registeredStats ??= StatRule.Registered(
                    api.World.Blocks.Where(b => b?.Code != null).Select(b => b.Code.ToString()),
                    api.World.EntityTypes.Where(e => e?.Code != null).Select(e => e.Code.ToString()));
                var tracker = new StatTracker(registeredStats.Where(rule =>
                    rule.Enabled(api.ModLoader.IsModEnabled, mods.Contains, lore)));
                sessions.Add(p.PlayerUID, session = new(p, book, tracker));
                if (lifetime.TryGetValue(p.PlayerUID, out var stats)) session.Stats = stats;
                else lifetime[p.PlayerUID] = session.Stats;
                book.Signal("visit", ++data.Visits);
                ScanInventory(session, true);
                if (data.Visits > 1 && session.Items.Keys.Any(x => x.StartsWith("game:bread-"))) book.Signal("returnfood");
                book.Milestones();
            }
            Sync(session, true);
            return;
        }
        if (!sessions.TryGetValue(p.PlayerUID, out var s)) return;
        if (packet.Kind == "statlore") { Record(p, 14); return; }
        if (packet.Kind == "aim")
        {
            if (packet.Position is not { } pos || pos.dimension != p.Entity.Pos.Dimension) return;
            if (p.Entity.Pos.SquareDistanceTo(pos.X + 0.5, pos.InternalY + 0.5, pos.Z + 0.5) > 100) return;
            var block = api.World.BlockAccessor.GetBlock(pos);
            if (block?.Code != null && block.Id == packet.Target) s.Book.Event("aim", block.Code.ToString());
        }
        else if (packet.Kind == "look")
        {
            // Aiming without interacting does not update ServerPlayer.CurrentEntitySelection.
            var target = api.World.GetEntityById(packet.Target);
            if (target?.Code == null || target.Pos.Dimension != p.Entity.Pos.Dimension) return;
            double distanceSquared = target.Pos.SquareDistanceTo(p.Entity.Pos);
            if (distanceSquared > 100) return;
            s.Book.Event("look", target.Code.ToString());
            if (target.Code.Domain == "cartwrightscaravan" && !s.Book.Data.Done.Contains("cartcargo") &&
                target.GetBehavior<EntityBehaviorAttachable>()?.Inventory is { } cargo)
            {
                foreach (ItemSlot slot in cargo)
                {
                    if (slot.Itemstack?.Collectible?.Code is not { Domain: "game", Path: "barrel" or "crate" }) continue;
                    s.Book.Signal("cartcargo");
                    break;
                }
            }
            if (distanceSquared > 9) s.Book.Signal("farlook");
            if (target.Attributes.GetBool("progressivebleeding:active")) s.Book.Signal("bleed");
        }
        else
        {
            // Progress.Event only accepts exact targets of active client rules.
            s.Book.Event("client", packet.Kind);
            RecordDetail(p, "client", packet.Kind);
        }
    }
    private void Sync(Session s, bool full = false)
    {
        var b = s.Book;
        if (!full && b.Changed.Count == 0 && !s.StatsDirty) return;
        if (b.Awards.Count > 0) b.Milestones();
        IEnumerable<Node> nodes = full ? b.Active : b.Changed.Select(i => Catalog.All[i]);
        int[] values = nodes.SelectMany(n => new[] { n.Index, b.Value(n) }).ToArray();
        channel.SendPacket(new Snapshot
        {
            Initial = full, Values = values, Awards = b.Awards.Select(n => n.Index).ToArray(),
            StatKeys = full ? s.Tracker.Keys : [],
            Stats = full || s.StatsDirty ? s.Stats.SnapshotValues(s.Tracker.Keys) : []
        }, s.Player);
        s.Dirty = true;
        if (full || b.Awards.Count > 0) Save(s);
        s.StatsDirty = false;
        b.Changed.Clear();
        b.Awards.Clear();
    }
    private static void Save(Session s)
    {
        if (!s.Dirty && s.Book.Changed.Count == 0) return;
        s.Player.SetModdata(Key, s.Book.Data.Save());
        s.Dirty = false;
    }
    private void WorldSave()
    {
        foreach (var s in sessions.Values) { s.Book.Signal("save"); Save(s); }
        SaveLifetime();
    }
    private void Leave(IServerPlayer p)
    {
        ready.Remove(p.PlayerUID);
        if (sessions.Remove(p.PlayerUID, out var s)) Save(s);
        SaveLifetime();
    }
    private Progress? Book(IServerPlayer? p) => p == null ? null : sessions.GetValueOrDefault(p.PlayerUID)?.Book;
    private void Record(IServerPlayer? player, int stat, int amount = 1)
    {
        if (player == null || player.WorldData.CurrentGameMode != EnumGameMode.Survival ||
            !sessions.TryGetValue(player.PlayerUID, out var session)) return;
        session.StatsDirty |= session.Stats.Add(stat, amount);
    }
    private void RecordMaximum(IServerPlayer? player, int stat, int value)
    {
        if (player == null || player.WorldData.CurrentGameMode != EnumGameMode.Survival ||
            !sessions.TryGetValue(player.PlayerUID, out var session)) return;
        session.StatsDirty |= session.Stats.Max(stat, value);
    }
    private void RecordDetail(IServerPlayer? player, string action, string code)
    {
        if (player == null || player.WorldData.CurrentGameMode != EnumGameMode.Survival ||
            !sessions.TryGetValue(player.PlayerUID, out var session)) return;
        session.StatsDirty |= session.Tracker.Record(session.Stats, action, code);
    }
    private void ActivityEvent(IServerPlayer? player, string action, AssetLocation code)
    {
        string name = code.ToString();
        Book(player)?.Event(action, name);
        RecordDetail(player, action, name);
    }
    private void SaveLifetime() => api.StoreModConfig(lifetime, "vssamod-lifetime-stats.json");
    private void Respawn(IServerPlayer p)
    {
        if (sessions.TryGetValue(p.PlayerUID, out var s)) { s.Last = null; s.Book.Signal("respawn"); }
    }
    private void Place(IServerPlayer p, int oldId, BlockSelection sel, ItemStack stack)
    {
        var code = api.World.BlockAccessor.GetBlock(sel.Position)?.Code;
        if (code == null || code.Path == "air") code = stack?.Collectible?.Code;
        if (code != null) ActivityEvent(p, "place", code);
        Record(p, 1);
    }
    private void Break(IServerPlayer p, int oldId, BlockSelection sel)
    {
        if (api.World.GetBlock(oldId)?.Code is { } code) ActivityEvent(p, "break", code);
        Record(p, 2);
    }
    // RightClickPickup removes the torch before DidUseBlock. Match the same interaction
    // so a permission check alone cannot count as a pickup.
    private bool BeforeUse(IServerPlayer p, BlockSelection sel)
    {
        if (p != null && sessions.TryGetValue(p.PlayerUID, out var s) && !s.Book.Data.Done.Contains("clickuptorches") &&
            api.World.BlockAccessor.GetBlock(sel.Position)?.Code is { Domain: "game" } code && code.Path.StartsWith("torch-"))
        {
            s.TorchSelection = sel;
            s.TorchCode = code;
        }
        return true;
    }
    private void Use(IServerPlayer p, BlockSelection sel)
    {
        var block = api.World.BlockAccessor.GetBlock(sel.Position);
        if (sessions.TryGetValue(p.PlayerUID, out var s) && s.TorchSelection == sel)
        {
            if (block?.Id == 0 && s.TorchCode != null) s.Book.Event("break", s.TorchCode.ToString());
            s.TorchSelection = null;
            s.TorchCode = null;
        }
        if (block?.Code is { } code) ActivityEvent(p, "use", code);
        Record(p, 3);
    }
    private void Death(Entity entity, DamageSource source)
    {
        if (entity is EntityPlayer victim)
        {
            Record(victim.Player as IServerPlayer, 6);
            if (source != null) RecordDetail(victim.Player as IServerPlayer, "death", source.Source.ToString());
        }
        if (source?.GetCauseEntity() is EntityPlayer killer && entity.Code != null)
        { ActivityEvent(killer.Player as IServerPlayer, "kill", entity.Code); Record(killer.Player as IServerPlayer, 4); }
    }
    private void Mount(EntityAgent rider, IMountableSeat seat)
    {
        if (rider is EntityPlayer e && e.Player is IServerPlayer player)
        {
            if (seat?.MountSupplier?.OnEntity?.Code is { } code) ActivityEvent(player, "ride", code);
            Record(player, 5);
        }
    }
    private void Dismount(EntityAgent rider, IMountableSeat seat)
    {
        if (rider is EntityPlayer e && seat?.MountSupplier?.OnEntity?.Code is { } code &&
            Catalog.All.First(n => n.Id == "jaunt").Matches(code.ToString()))
            Book(e.Player as IServerPlayer)?.Signal("dismount");
    }

    private static readonly string[] inventories = ["hotbar", "backpack", "character"];
    private static void ScanInventory(Session s, bool initial = false)
    {
        s.Items.Clear();
        foreach (string id in inventories)
        {
            var inv = s.Player.InventoryManager.GetOwnInventory(id);
            if (inv == null) continue;
            if (id == "character" && inv.Count > (int)EnumCharacterDressType.ArmorBody &&
                !inv[(int)EnumCharacterDressType.ArmorBody].Empty &&
                (!inv[(int)EnumCharacterDressType.UpperBody].Empty || !inv[(int)EnumCharacterDressType.UpperBodyOver].Empty))
                s.Book.Signal("layered");
            foreach (ItemSlot slot in inv)
            {
                if (slot?.Itemstack?.Collectible?.Code is not { } code) continue;
                if (code is { Domain: "immersivemaps", Path: "map-papyrus" or "map-parchment" } &&
                    slot.Itemstack.Attributes.HasAttribute("mapPositionX") && slot.Itemstack.Attributes.HasAttribute("mapPositionZ"))
                    s.Book.Signal("charted");
                string name = code.ToString();
                s.Items[name] = s.Items.GetValueOrDefault(name) + slot.StackSize;
            }
        }
        s.Book.Inventory(s.Items, initial);
    }
    private void Tick(float dt)
    {
        cycle++;
        foreach (var s in sessions.Values)
        {
            if (s.Player.Entity is not { } e) continue;
            if (s.Player.WorldData.CurrentGameMode == EnumGameMode.Survival)
            {
                // RegisterGameTickListener supplies elapsed seconds, not milliseconds.
                s.SurvivalSeconds += dt;
                int wholeSeconds = (int)s.SurvivalSeconds;
                if (wholeSeconds > 0)
                {
                    s.SurvivalSeconds -= wholeSeconds;
                    s.StatsDirty |= s.Stats.AddSurvivalSeconds(wholeSeconds);
                }
                int day = (int)Math.Floor(api.World.Calendar.TotalDays);
                if (s.LastDay is { } prior && day > prior) Record(s.Player, 10, day - prior);
                s.LastDay = day;
            }
            else s.LastDay = (int)Math.Floor(api.World.Calendar.TotalDays);
            if (e.Alive)
            {
                Observe(s, e);
                if (s.Player.WorldData.CurrentGameMode != EnumGameMode.Survival)
                    s.Walk = s.Swim = s.RideDistance = 0;
                ScanInventory(s);
            }
            else s.Last = null;
            Sync(s);
            if (cycle % 20 == 0) Save(s);
        }
        if (cycle % 20 == 0) SaveLifetime();
    }
    private void Observe(Session s, EntityPlayer e)
    {
        var b = s.Book;
        var world = api.World;
        var pos = e.Pos;
        if (e.MountedOn != null && !s.Player.WorldData.FreeMove)
        {
            if (s.Player.WorldData.CurrentGameMode == EnumGameMode.Survival && s.LastMounted is { } oldRide && oldRide.Dimension == pos.Dimension)
            {
                double ridden = Math.Sqrt(Math.Pow(pos.X - oldRide.X, 2) + Math.Pow(pos.Z - oldRide.Z, 2));
                if (ridden <= 8)
                {
                    s.RideDistance += ridden;
                    if (s.RideDistance >= 1)
                    {
                        int distance = (int)s.RideDistance;
                        Record(s.Player, 9, distance);
                        s.RideDistance %= 1;
                    }
                }
            }
            s.LastMounted = pos.Copy();
        }
        else s.LastMounted = null;
        if (e.MountedOn == null && !s.Player.WorldData.FreeMove)
        {
            if (s.Last is { } old && old.Dimension == pos.Dimension)
            {
                var distance = Math.Sqrt(Math.Pow(pos.X - old.X, 2) + Math.Pow(pos.Z - old.Z, 2));
                if (distance <= 8 && Math.Abs(pos.Y - old.Y) < 8)
                {
                    if (e.Swimming) s.Swim += distance;
                    else if (e.OnGround) s.Walk += distance;
                    if (s.Walk >= 1) { int walked = (int)s.Walk; b.Signal("walk", walked); Record(s.Player, 7, walked); s.Walk %= 1; }
                    if (s.Swim >= 1) { int swum = (int)s.Swim; b.Signal("swim", swum); Record(s.Player, 8, swum); s.Swim %= 1; }
                }
            }
            s.Last = pos.Copy();
        }
        else s.Last = null;
        var attrs = e.WatchedAttributes;
        if (attrs.GetBool("carrying") || attrs.GetBool("carried")) b.Signal("companion");
        bool crawling = attrs.GetBool("crawlanddive:crawling");
        bool downed = attrs.GetBool("downed") && !attrs.GetBool("downeddied");
        if (crawling) b.Signal("crawl");
        if (downed) b.Signal("downed");
        if (attrs.GetFloat("intoxication") > 0) b.Signal("tipsy");
        var carried = attrs.GetTreeAttribute("carryon:Carried");
        bool carrying = false;
        if (carried != null)
        {
            foreach (var side in new[] { "Hands", "Back" })
            {
                if (carried.GetTreeAttribute(side)?.GetItemstack("Stack") is not { } stack) continue;
                carrying = true;
                b.Signal("carry");
                if (side == "Back") b.Signal("back");
                var code = stack.Collectible?.Code ?? world.GetBlock(stack.Id)?.Code;
                if (code is { Domain: "game" } && (code.Path is "crate" or "barrel" || code.Path.StartsWith("chest-")))
                    b.Signal("barrel");
            }
        }
        s.StatsDirty |= s.Tracker.Observe(s.Stats, s.Player.WorldData.CurrentGameMode == EnumGameMode.Survival,
            carrying, crawling, downed);
        if (pos.Dimension != 0) return;
        var spawn = world.DefaultSpawnPosition;
        int range = (int)Math.Sqrt(Math.Pow(spawn.X - pos.X, 2) + Math.Pow(spawn.Z - pos.Z, 2));
        b.Signal("range", range);
        RecordMaximum(s.Player, 11, range);
        double height = pos.Y - world.SeaLevel;
        RecordMaximum(s.Player, 12, Math.Max(0, (int)Math.Floor(height)));
        RecordMaximum(s.Player, 13, Math.Max(0, (int)Math.Floor(-height)));
        if (height <= -25) b.Signal("valley");
        if (height >= 50) b.Signal("summit");
        if (height >= 85) b.Signal("summit2");
        var hour = world.Calendar.HourOfDay;
        if (height > 0 && hour is >= 5 and < 6 && e.OnGround) b.Signal("dawn");
        if (height >= 20 && hour is >= 18 and < 19 && e.OnGround) b.Signal("sunset");
        if (hour < 1 && e.MountedOn == null) b.Signal("midnight");
        var feet = pos.AsBlockPos;
        feet.Y = (int)Math.Floor(pos.Y - .05);
        if (e.OnGround && world.BlockAccessor.GetBlock(feet)?.Code is { } ground) b.Event("stand", ground.ToString());
        if (cycle % 2 == 0)
        {
            var climatePos = pos.AsBlockPos;
            climatePos.Y = Math.Clamp(climatePos.Y, 0, world.BlockAccessor.MapSizeY - 1);
            var temp = world.BlockAccessor.GetClimateAt(climatePos, EnumGetClimateMode.NowValues)?.Temperature;
            if (temp < 0)
            {
                b.Signal("frosty");
                if (Lit(e.RightHandItemSlot) || Lit(e.LeftHandItemSlot)) b.Signal("warmtorch");
            }
            if (temp >= 30) b.Signal("summer");
            if (!b.Data.Done.Contains("simplevoicechat") && world.AllOnlinePlayers.Any(other =>
                    other.PlayerUID != s.Player.PlayerUID && other.Entity is { Alive: true } peer &&
                    peer.Pos.Dimension == pos.Dimension && pos.SquareDistanceTo(peer.Pos) < 36)) b.Signal("company");
            if (!b.Data.Done.Contains("realsmoke") && api.ObjectCache.GetValueOrDefault("realsmoke:smokeAmountNear") is System.Func<double,double,double,double,int> smoke)
            {
                var eye = e.LocalEyePos;
                try { if (smoke(pos.X + eye.X, pos.Y + eye.Y, pos.Z + eye.Z, .5) > 0) b.Signal("smoke"); }
                catch (Exception ex)
                {
                    if (!smokeWarning) api.Logger.Warning("[vssamod] Real Smoke: {0}", ex.Message);
                    smokeWarning = true;
                }
            }
        }
    }
    private static bool Lit(ItemSlot slot) => slot?.Itemstack?.Collectible?.Code is { Domain: "game" } code &&
        code.Path.StartsWith("torch-") && code.Path.Contains("-lit-");

    public override void Dispose()
    {
        if (api == null) return;
        api.Event.PlayerReady -= Ready;
        api.Event.PlayerDisconnect -= Leave;
        api.Event.PlayerRespawn -= Respawn;
        api.Event.GameWorldSave -= WorldSave;
        api.Event.DidPlaceBlock -= Place;
        api.Event.DidBreakBlock -= Break;
        api.Event.CanUseBlock -= BeforeUse;
        api.Event.DidUseBlock -= Use;
        api.Event.OnEntityDeath -= Death;
        api.Event.EntityMounted -= Mount;
        api.Event.EntityUnmounted -= Dismount;
        api.Event.UnregisterGameTickListener(tick);
        sessions.Clear();
        ready.Clear();
    }
}


