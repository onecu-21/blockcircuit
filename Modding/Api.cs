// The mod-facing API. Names follow Fabric so that Fabric modders can read it:
// ModInitializer, Registry.Register(Registries.BLOCK, ...), and Fabric API style events.
namespace BlockCircuit.Api;

/// <summary>The "main" entrypoint, run once before the registries freeze.</summary>
public interface ModInitializer { void OnInitialize(); }
/// <summary>The "client" entrypoint, run after every main entrypoint.</summary>
public interface ClientModInitializer { void OnInitializeClient(); }

public static class Identifier
{
    public static ContentId Of(string @namespace, string path) => new(@namespace + ":" + path);
}

public sealed class BlockSettings
{
    internal string? DisplayName;
    internal float Hardness = .4f;
    internal bool IsTransparent, Falls, Usable;
    internal Block Fallback = Block.Stone;
    internal BlockCategory Group = BlockCategory.Decor;
    BlockSettings() { }
    public static BlockSettings Create() => new();
    public BlockSettings Named(string name) { DisplayName = name; return this; }
    /// <summary>Mining time in seconds.</summary>
    public BlockSettings Strength(float hardness) { Hardness = hardness; return this; }
    public BlockSettings Transparent() { IsTransparent = true; return this; }
    public BlockSettings AffectedByGravity() { Falls = true; return this; }
    /// <summary>Right click fires UseBlockCallback instead of placing. Sneak to place against it.</summary>
    public BlockSettings Interactable() { Usable = true; return this; }
    /// <summary>The built-in texture used when the mod ships none.</summary>
    public BlockSettings LooksLike(Block block) { Fallback = block; return this; }
    public BlockSettings Category(BlockCategory category) { Group = category; return this; }
}

public sealed class ItemSettings
{
    internal string? DisplayName;
    internal int Count = 64;
    ItemSettings() { }
    public static ItemSettings Create() => new();
    public ItemSettings Named(string name) { DisplayName = name; return this; }
    public ItemSettings MaxCount(int count) { Count = count; return this; }
}

public sealed class RegistryKey<T> { internal RegistryKey() { } }

public static class Registries
{
    public static readonly RegistryKey<BlockSettings> BLOCK = new();
    public static readonly RegistryKey<ItemSettings> ITEM = new();
}

public static class Registry
{
    /// <summary>Valid only inside OnInitialize. A block also gets the item that places it.</summary>
    public static ContentId Register<T>(RegistryKey<T> registry, ContentId id, T settings)
    {
        var target = Modding.ModLoader.Registering
            ?? throw new InvalidOperationException("Content can only be registered from OnInitialize.");
        ArgumentNullException.ThrowIfNull(settings);
        switch (settings)
        {
            case BlockSettings block:
                var name = block.DisplayName ?? Title(id);
                target.Blocks.Register(id, new BlockInfo(Block.Air, name, block.Group, 0x808080, BlockPattern.Plain,
                    block.Hardness, block.IsTransparent, block.Fallback, block.Falls)
                { Interactable = block.Usable, Texture = Modding.ModLoader.BlockTexture(id) });
                target.Items.Register(id, new(name));
                break;
            case ItemSettings item:
                target.Items.Register(id, new(item.DisplayName ?? Title(id), item.Count));
                break;
            default: throw new ArgumentException("Unknown registry.", nameof(registry));
        }
        return id;
    }

    static string Title(ContentId id)
    {
        var path = id.ToString()[(id.ToString().IndexOf(':') + 1)..];
        return string.Join(' ', path.Split('_', '/').Where(word => word.Length > 0).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
    }
}

/// <summary>Listeners run in registration order. One that throws is reported and removed.</summary>
public sealed class Event<T> where T : Delegate
{
    T[] listeners = [];
    public void Register(T listener) { ArgumentNullException.ThrowIfNull(listener); listeners = [.. listeners, listener]; }
    internal void Clear() => listeners = [];
    internal IEnumerable<T> Listeners => listeners;
    internal void Disable(T listener, Exception error)
    {
        listeners = listeners.Where(other => other != listener).ToArray();
        Modding.ModLoader.Report($"A {typeof(T).Name} listener failed and was disabled: {error.GetType().Name}: {error.Message}");
    }
}

public enum ActionResult { PASS, SUCCESS, FAIL }

/// <summary>Events run only where the world is simulated: singleplayer and the multiplayer host.</summary>
public static class ServerTickEvents
{
    public delegate void Tick(World world);
    public static readonly Event<Tick> START_SERVER_TICK = new();
    public static readonly Event<Tick> END_SERVER_TICK = new();
    internal static void Invoke(Event<Tick> target, World world)
    {
        foreach (var listener in target.Listeners)
            try { listener(world); } catch (Exception error) { target.Disable(listener, error); }
    }
}

public static class PlayerBlockBreakEvents
{
    /// <summary>Return false to keep the block.</summary>
    public delegate bool Before(World world, Cell pos, ContentId state);
    public delegate void After(World world, Cell pos, ContentId state);
    public static readonly Event<Before> BEFORE = new();
    public static readonly Event<After> AFTER = new();
    internal static bool Allows(World world, Cell pos, ContentId state)
    {
        foreach (var listener in BEFORE.Listeners)
            try { if (!listener(world, pos, state)) return false; } catch (Exception error) { BEFORE.Disable(listener, error); }
        return true;
    }
    internal static void Broke(World world, Cell pos, ContentId state)
    {
        foreach (var listener in AFTER.Listeners)
            try { listener(world, pos, state); } catch (Exception error) { AFTER.Disable(listener, error); }
    }
}

public static class UseBlockCallback
{
    /// <summary>Fired for levers and Interactable blocks. Anything but PASS ends the interaction.</summary>
    public delegate ActionResult Use(World world, Cell pos, ContentId state);
    public static readonly Event<Use> EVENT = new();
    internal static ActionResult Invoke(World world, Cell pos, ContentId state)
    {
        foreach (var listener in EVENT.Listeners)
            try
            {
                var result = listener(world, pos, state);
                if (result != ActionResult.PASS) return result;
            }
            catch (Exception error) { EVENT.Disable(listener, error); }
        return ActionResult.PASS;
    }
}
