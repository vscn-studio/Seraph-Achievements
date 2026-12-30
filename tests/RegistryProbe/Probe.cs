using Vintagestory.API.Common;
using Vintagestory.API.Server;
[assembly: ModInfo("Registry check", "vsaregistrycheck", Version = "1.0.0")]
public class Probe : ModSystem
{
    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () =>
        {
            var root = api.GetOrCreateDataPath("check");
            File.WriteAllLines(Path.Combine(root, "enabled.txt"), api.ModLoader.Mods.Select(m => m.Info?.ModID).OfType<string>());
            File.WriteAllLines(Path.Combine(root, "blocks.txt"), api.World.Blocks.Where(b => b?.Code != null).Select(b => b.Code.ToString()));
            File.WriteAllLines(Path.Combine(root, "items.txt"), api.World.Collectibles.Where(c => c?.Code != null).Select(c => c.Code.ToString()));
            File.WriteAllLines(Path.Combine(root, "entities.txt"), api.World.EntityTypes.Where(e => e?.Code != null).Select(e => e.Code.ToString()));
            api.Logger.Notification("[vssamod test] registry written");
        });
    }
}
