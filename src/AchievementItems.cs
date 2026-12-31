using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace SeraphAchievements;

// One cache per client world, shared by the journal and unlock notifications.
internal sealed class AchievementItems(ICoreClientAPI api)
{
    private readonly Dictionary<int, DummySlot?> slots = [];
    private readonly ElementBounds clip = ElementBounds.Fixed(0, 0, 1, 1);
    private ILookup<string, ItemStack>? handbook;
    private ILookup<string, CollectibleObject>? registry;

    internal DummySlot? Get(Node node)
    {
        // An unlock can arrive before the handbook has finished loading.
        if (handbook == null && ObjectCacheUtil.TryGet<ItemStack[]>(api, "handbookallstacks") is { Length: > 0 } stacks)
        {
            handbook = stacks.Where(s => s?.Collectible?.Code != null && !s.Collectible.IsMissing)
                .ToLookup(s => s.Collectible.Code.Domain);
            slots.Clear();
        }
        if (slots.TryGetValue(node.Index, out var slot)) return slot;
        var stack = Find(node.Icon);
        if (stack == null && node.Icon != node.Target && node.Action is "have" or "kinds" or "groups" or "place" or "break" or "stand" or "use" or "aim")
            stack = Find(node.Target);
        stack ??= Find("game:gear-temporal");
        return slots[node.Index] = stack == null ? null : new DummySlot(stack);
    }

    private ItemStack? Find(string codes)
    {
        // Handbook entries include the attributes needed by some modded models.
        var patterns = codes.Split(',').Select(code => new AssetLocation(code)).ToArray();
        if (handbook != null)
        {
            foreach (var pattern in patterns)
            {
                var stack = handbook[pattern.Domain].FirstOrDefault(s => WildcardUtil.Match(pattern, s.Collectible.Code));
                if (stack != null) return stack.Clone();
            }
        }

        registry ??= api.World.Collectibles.Where(c => c?.Code != null && !c.IsMissing).ToLookup(c => c.Code.Domain);
        foreach (var pattern in patterns)
        {
            var item = registry[pattern.Domain].FirstOrDefault(c => WildcardUtil.Match(pattern, c.Code));
            if (item != null) return new ItemStack(item);
        }
        return null;
    }

    // The slot is relative to the parent's content area, in unscaled GUI units.
    public void Render(Node node, ElementBounds parent, double x, double y, double size, float dt, float opacity = 1)
    {
        clip.ParentBounds = parent;
        clip.fixedX = x;
        clip.fixedY = y;
        clip.fixedWidth = clip.fixedHeight = size;
        clip.CalcWorldBounds();
        api.Render.PushScissor(clip, true);
        try
        {
            if (Get(node) is not { } slot) return;
            double width = clip.InnerWidth;
            float itemSize = (float)(width * GuiElementPassiveItemSlot.unscaledItemSize / GuiElementPassiveItemSlot.unscaledSlotSize);
            int color = ColorUtil.ColorFromRgba(255, 255, 255, (int)Math.Round(opacity * 255));
            api.Render.RenderItemstackToGui(slot, clip.renderX + width / 2, clip.renderY + width / 2,
                450, itemSize, color, dt, true, false, false);
        }
        catch (Exception ex)
        {
            slots[node.Index] = null;
            api.Logger.Warning("[vssamod] Cannot display item for {0}: {1}", node.Id, ex.Message);
        }
        finally { api.Render.PopScissor(); }
    }
}
