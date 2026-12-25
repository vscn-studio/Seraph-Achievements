using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace SeraphAchievements;

public sealed class AchievementServer : ModSystem
{
    private const string Key = "vssamod:journal";
    private sealed class Session(IServerPlayer player, Progress progress)
    {
        public readonly IServerPlayer Player = player;
        public readonly Progress Book = progress;
        public readonly Dictionary<string, int> Items = [];
        public EntityPos? Last;
        public double Walk, Swim;
        public bool Dirty = true;
    }
    private readonly Dictionary<string, Session> sessions = [];
    private readonly HashSet<string> ready = [];
    private ICoreServerAPI api = null!;
    private IServerNetworkChannel channel = null!;
    private long tick;
    private int cycle;
    private bool smokeWarning;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;
    public override void StartServerSide(ICoreServerAPI server)
    {
        api = server;
        channel = api.Network.RegisterChannel("vssamod").RegisterMessageType<Activity>()
            .RegisterMessageType<Snapshot>().SetMessageHandler<Activity>(Receive);
        api.Event.PlayerReady += Ready;
        api.Event.PlayerDisconnect += Leave;
        api.Event.PlayerRespawn += Respawn;
        api.Event.GameWorldSave += WorldSave;
        api.Event.DidPlaceBlock += Place;
        api.Event.DidBreakBlock += Break;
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
                var enabled = Catalog.All.Where(n => n.Gate.Length == 0 || n.Gate == "!lore" && lore ||
                    n.Gate.StartsWith('~') && api.ModLoader.IsModEnabled(n.Mod) ||
                    n.Gate.StartsWith('@') && mods.Contains(n.Mod) ||
                    n.Gate[0] != '@' && n.Gate[0] != '~' && n.Gate != "!lore" && api.ModLoader.IsModEnabled(n.Gate))
                    .Select(n => n.Index).ToHashSet();
                foreach (int index in packet.Enabled ?? [])
                    if (index >= 0 && index < Catalog.All.Length && Catalog.All[index].Gate.StartsWith('@') &&
                        mods.Contains(Catalog.All[index].Mod)) enabled.Add(index);
                var data = Journal.Read(p.GetModdata(Key));
                var book = new Progress(data, Catalog.All.Where(n => enabled.Contains(n.Index)));
                sessions.Add(p.PlayerUID, session = new(p, book));
                book.Signal("visit", ++data.Visits);
                ScanInventory(session, true);
                if (data.Visits > 1 && session.Items.Keys.Any(x => x.StartsWith("game:bread-"))) book.Signal("returnfood");
                book.Milestones();
            }
            Sync(session, true);
            return;
        }
        if (!sessions.TryGetValue(p.PlayerUID, out var s)) return;
        if (packet.Kind == "look")
        {
            // Aiming without interacting does not update ServerPlayer.CurrentEntitySelection.
            var target = api.World.GetEntityById(packet.Target);
            if (target?.Code == null || target.Pos.Dimension != p.Entity.Pos.Dimension || target.Pos.SquareDistanceTo(p.Entity.Pos) > 100) return;
            s.Book.Event("look", target.Code.ToString());
            if (target.Attributes.GetBool("progressivebleeding:active")) s.Book.Signal("bleed");
        }
        else if (packet.Kind is "handbook" or "character" or "study" or "lore" or "chinese" or "read" or "detail" or "ore" or "animal" or "rebind" or "chapter" or "scroll")
            s.Book.Event("client", packet.Kind);
    }
    private void Sync(Session s, bool full = false)
    {
        var b = s.Book;
        if (!full && b.Changed.Count == 0) return;
        if (b.Awards.Count > 0) b.Milestones();
        IEnumerable<Node> nodes = full ? b.Active : b.Changed.Select(i => Catalog.All[i]);
        int[] values = nodes.SelectMany(n => new[] { n.Index, b.Value(n) }).ToArray();
        channel.SendPacket(new Snapshot { Initial = full, Values = values }, s.Player);
        foreach (var n in b.Awards)
        {
            api.SendIngameDiscovery(s.Player, Catalog.DiscoveryPrefix + n.Id, $"成就达成  ·  {n.Title}");
            s.Player.SendLocalisedMessage(GlobalConstants.GeneralChatGroup, "vssamod:chat", n.Title, n.Description);
        }
        s.Dirty = true;
        if (full || b.Awards.Count > 0) Save(s);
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
    }
    private void Leave(IServerPlayer p)
    {
        ready.Remove(p.PlayerUID);
        if (sessions.Remove(p.PlayerUID, out var s)) Save(s);
    }
    private Progress? Book(IServerPlayer? p) => p == null ? null : sessions.GetValueOrDefault(p.PlayerUID)?.Book;
    private void Respawn(IServerPlayer p)
    {
        if (sessions.TryGetValue(p.PlayerUID, out var s)) { s.Last = null; s.Book.Signal("respawn"); }
    }
    private void Place(IServerPlayer p, int oldId, BlockSelection sel, ItemStack stack)
    {
        var code = api.World.BlockAccessor.GetBlock(sel.Position)?.Code;
        if (code == null || code.Path == "air") code = stack?.Collectible?.Code;
        if (code != null) Book(p)?.Event("place", code.ToString());
    }
    private void Break(IServerPlayer p, int oldId, BlockSelection sel)
    {
        if (api.World.GetBlock(oldId)?.Code is { } code) Book(p)?.Event("break", code.ToString());
    }
    private void Use(IServerPlayer p, BlockSelection sel)
    {
        if (api.World.BlockAccessor.GetBlock(sel.Position)?.Code is { } code) Book(p)?.Event("use", code.ToString());
    }
    private void Death(Entity entity, DamageSource source)
    {
        if (source?.GetCauseEntity() is EntityPlayer killer && entity.Code != null)
            Book(killer.Player as IServerPlayer)?.Event("kill", entity.Code.ToString());
    }
    private void Mount(EntityAgent rider, IMountableSeat seat)
    {
        if (rider is EntityPlayer e && seat?.MountSupplier?.OnEntity?.Code is { } code)
            Book(e.Player as IServerPlayer)?.Event("ride", code.ToString());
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
            foreach (ItemSlot slot in inv)
            {
                if (slot?.Itemstack?.Collectible?.Code is not { } code) continue;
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
            if (e.Alive)
            {
                Observe(s, e);
                ScanInventory(s);
            }
            else s.Last = null;
            Sync(s);
            if (cycle % 20 == 0) Save(s);
        }
    }
    private void Observe(Session s, EntityPlayer e)
    {
        var b = s.Book;
        var world = api.World;
        var pos = e.Pos;
        if (e.MountedOn == null && !s.Player.WorldData.FreeMove)
        {
            if (s.Last is { } old && old.Dimension == pos.Dimension)
            {
                var distance = Math.Sqrt(Math.Pow(pos.X - old.X, 2) + Math.Pow(pos.Z - old.Z, 2));
                if (distance <= 8 && Math.Abs(pos.Y - old.Y) < 8)
                {
                    if (e.Swimming) s.Swim += distance;
                    else if (e.OnGround) s.Walk += distance;
                    if (s.Walk >= 1) { b.Signal("walk", (int)s.Walk); s.Walk %= 1; }
                    if (s.Swim >= 1) { b.Signal("swim", (int)s.Swim); s.Swim %= 1; }
                }
            }
            s.Last = pos.Copy();
        }
        else s.Last = null;
        var attrs = e.WatchedAttributes;
        if (attrs.GetBool("crawlanddive:crawling")) b.Signal("crawl");
        if (attrs.GetBool("downed") && !attrs.GetBool("downeddied")) b.Signal("downed");
        if (attrs.GetFloat("intoxication") > 0) b.Signal("tipsy");
        var carried = attrs.GetTreeAttribute("carryon:Carried");
        if (carried != null)
        {
            foreach (var side in new[] { "Hands", "Back" })
            {
                if (carried.GetTreeAttribute(side)?.GetItemstack("Stack") is not { } stack) continue;
                b.Signal("carry");
                if (side == "Back") b.Signal("back");
                var path = stack.Collectible?.Code?.Path ?? world.GetBlock(stack.Id)?.Code?.Path;
                if (path != null && (path.StartsWith("barrel") || path.StartsWith("chest"))) b.Signal("barrel");
            }
        }
        if (pos.Dimension != 0) return;
        var spawn = world.DefaultSpawnPosition;
        b.Signal("range", (int)Math.Sqrt(Math.Pow(spawn.X - pos.X, 2) + Math.Pow(spawn.Z - pos.Z, 2)));
        double height = pos.Y - world.SeaLevel;
        if (height <= -25) b.Signal("valley");
        if (height >= 50) b.Signal("summit");
        if (height >= 85) b.Signal("summit2");
        var hour = world.Calendar.HourOfDay;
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
        api.Event.DidUseBlock -= Use;
        api.Event.OnEntityDeath -= Death;
        api.Event.EntityMounted -= Mount;
        api.Event.EntityUnmounted -= Dismount;
        api.Event.UnregisterGameTickListener(tick);
        sessions.Clear();
        ready.Clear();
    }
}


