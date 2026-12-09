# Registry and Event API

This document describes the .NET 10 API and the v3 snapshot added in Phase 02. The slot and crafting contract of Phase 05 follows [inventory.md](inventory.md). It does not mean that general entities or a DLL mod loader are complete (a mod loader was added later; see [modding.md](modding.md)).

## Content IDs and registration lifetime

ContentId is a stable string identifier used at saving and API boundaries. The form is namespace:path and allows lowercase ASCII letters, digits, underscore, hyphen and dot. The path also allows slashes. Exactly one colon is required and neither side may be empty. There is no automatic case conversion. Examples: blockcircuit:oak_log, example:blue_stone.

Registry<T> registers with Register(ContentId, value) and returns an int runtime ID. Look values up with Get, GetId, GetRuntimeId and TryGetRuntimeId. Duplicate IDs, null values, uninitialized IDs and registration after freezing are rejected. Runtime IDs depend on registration order, so they are never written to files as persistent identifiers. It is int-based and is not bound by the 255 limit of byte.

The order of GameRegistries.Create(configure) is as follows.

1. The 182 built-in blocks (the existing 180 plus the crafting table and water; 179 placeable) are registered in BlockRegistry. Block items other than air / bedrock / water are also registered in the Item Registry, and a separate stick item is added. There are 180 items in total.
2. The configure callback registers extra blocks, items and entity types.
3. Blocks, Items and EntityTypes are all frozen.
4. The frozen GameRegistries is passed to the World constructor. If omitted, GameRegistries.Default is used.

Built-in persistent IDs are in the blockcircuit namespace made by turning the existing enum names into snake_case. The existing numbers 0–179 are kept for built-in compatibility. Renaming a built-in enum name would change its persistent ID, so it must be treated as a save-compatibility change. The runtime ID spaces of blocks, items and entity types are independent of each other.

~~~csharp
var registries = GameRegistries.Create(r =>
{
    r.Blocks.Register(new ContentId("example:blue_stone"),
        new BlockInfo(Block.Air, "Blue Stone", BlockCategory.Stone,
            0x4567AB, BlockPattern.Stone, TextureBlock: Block.Stone));
    r.Items.Register(new ContentId("example:blue_stone"),
        new ItemDefinition("Blue Stone", MaxStack: 64));
    r.EntityTypes.Register(new ContentId("example:marker"),
        new EntityTypeDefinition("Marker"));
});
var world = new World(generate: false, registries: registries);
var block = registries.Blocks.GetBlock(new ContentId("example:blue_stone"));
world.Place(new Cell(5, 5, 5), block);
~~~

BlockRegistry sets the registered BlockInfo.Id to the real runtime ID. Block.Air in the example is a placeholder of the input record and does not make the registered result air. TextureBlock is a fallback that reuses the atlas texture of a built-in block and must be a valid built-in ID. Look up the metadata of an extension block with world.Registries.Blocks.GetInfo(block). BlockCatalog is the compatibility boundary of built-in content, so do not use it to look up extension IDs of other worlds.

Registering a block does not automatically create the matching item. Register the needed item separately under the same string ID. ItemDefinition(Name, MaxStack) is the registration data boundary and MaxStack is validated as 1–1024. The real game's counts are managed by the Phase 05 slots, stacks and crafting, and the per-block Inventory array is a compatibility view of total counts. EntityTypeDefinition(Name) and the EntityTypes Registry provide only the type-registration boundary and implement no entity instances, spawning, AI or saving.

Registration is done on a single thread. After freezing, Registry lookups can be read concurrently, but the internal mutable state of the registered objects themselves is not synchronized. World, events, edits and saving are used on the simulation owner thread. GPU APIs are still called only on the rendering thread.

## Event subscription and when they run

Each World owns an independent Events (EventHub). Subscribe<T>(Action<T>) returns an IDisposable for unsubscribing. A snapshot of the current subscription list is called in subscription order. Subscribing / unsubscribing during a callback takes effect from the next Publish. Registering the same handler several times calls and releases each subscription separately.

~~~csharp
using var subscription = world.Events.Subscribe<BlockPlacedEvent>(placed =>
{
    Console.WriteLine(placed.World.GetPersistentId(placed.Cell));
});
~~~

| Event | Condition and timing of publication |
|---|---|
| BlockChangedEvent(World, Cell, Previous, Current) | A real change of the block's runtime value. Inside Place / Mine / history replay it is published after edit processing finishes. A low-level Set outside a transaction publishes immediately. |
| BlockPlacedEvent(World, Cell, Block) | After a successful public Place. Count deduction, edit history and circuit handling are reflected. Not published for a failed placement. |
| BlockBrokenEvent(World, Cell, Block) | After a successful public Mine. Count recovery and cleanup of unsupported parts are reflected. Not published for a failed mining. |
| GameTickEvent(World, Tick) | Published after World.Tick increments TickCount. Called on the real game's fixed 20 TPS path. |

Events are after-the-fact notifications and not cancellable pre-hooks. The BlockChanged delay means it is published after the edit transaction finishes, and does not send the callback itself to a work queue or another thread. A low-level Set or an undo / redo is not regarded as the same user-action event as a public Place / Mine. If only a lever's state changes, no block type change event is raised either. The circuit's internal BlockEvent queue is separate and keeps the existing circuit calculation.

A subscriber exception does not stop later subscribers or an already successful world edit. EventHub.Errors keeps the latest 128 exceptions. The caller must check them, and there is no automatic logging or retry. A world edit in an event callback can raise events again, so avoid recursive or infinite edit loops. EventHub itself does not guarantee multi-threaded subscribe / publish.

## Persistent IDs and the v3 snapshot

ExportSnapshot writes the v3 single JSON. It uses a string palette instead of runtime numbers, so the same blocks are restored even if the registration order of extension content changes. The existing 40×28×40 Cells and the optional ExtraCells also keep non-air cells outside the area. From Phase 03 the default World.Save writes a [v4 manifest and chunk files](storage.md), and this section describes the explicit v3 export format.

| Field | v3 contract |
|---|---|
| Version | 3 |
| Palette | array of persistent ID strings with no duplicates; records the blocks actually used |
| Cells | 44,800 int palette indices; order (y * 40 + z) * 40 + x |
| Counts | persistent ID → non-negative count; separated from the runtime array order |
| BlockData | cell coordinates inside the existing area and opaque JSON payloads; an empty array is allowed |
| ExtraCells | optional array of non-air cells outside the area; records world coordinates, persistent ID, JSON and lever-on state; empty array if missing |
| Switches | cells of levers that are on; circuit power is recomputed after loading |
| Position / Yaw / Pitch | existing player / camera fields; finiteness and the world boundary are validated |
| Seed / TerrainVersion / TickCount | generation metadata and elapsed ticks; TickCount is non-negative |

Loading validates palette IDs, duplicates, indices, cell counts, counts, payload positions, lever positions and metadata, prepares the new chunks / counts / extra data, and then replaces the active state. It never partially replaces the active world with invalid data. A currently registered block missing from Counts of v3 / v4 has count 0.

World.Load reads v1 / v2 / v3 / v4. It keeps existing numeric block IDs and counts, levers and generation info / player, and fills in starting counts for content that did not exist in the old v1. The default save is v4, and SaveLegacy is the v2 export for compatibility tools. If an extension Registry, cell payloads, unknown counts or cells outside the area cannot be represented in v2, SaveLegacy is refused. The byte snapshot of World.Blocks is also only for old compatibility and is rejected by a checked conversion if a real block over 255 exists. Ordinary saves do not use this snapshot.

## Missing content and extra data

An unknown palette ID is replaced by Stone on screen / in collision while the original ContentId is preserved per cell. GetPersistentId(cell) returns the original ID. Unknown Counts are kept separately in UnknownInventory. GetBlockData / SetBlockData read / set a cell's JSON data and clone the JsonElement so it can cross the save boundary. Air cells and Undefined JSON cannot be set.

Saving again with no registration keeps the original ID, payload and counts. Loading after registering the matching content again restores that type. A missing block cannot be mined by ordinary Mine, so the fallback Stone is recovered, preventing behavior that loses the original. An intentional low-level Set replacement removes the cell's missing ID and payload, so back up first if you want recovery. Automatic restoration does not mean that the payload's meaning is interpreted or that the mod's logic is run.

## Backing up and replacing existing files

When saving v3 to an existing v1 / v2 file path, the existing file is first copied to backups/<name>-legacy-v<version>-<GUID>.json in the same directory. If the backup cannot be made, the new save does not proceed. Load itself never converts and overwrites a file automatically.

An explicit v3 ExportSnapshot writes UTF-8 to a unique .tmp-<GUID> file in the same directory, calls Flush(true), and then uses File.Replace for an existing file and File.Move for a new file. The temporary file is cleaned up after failure or completion. An unsupported replacement or an I/O failure is passed to the caller, and an existing healthy file is never partially overwritten directly. This path is for save-failure safety and does not guarantee power-failure durability on every file system or fsync the directory. Concurrent save calls are not supported. A migration backup is not added for every ordinary v3 → v3 save. The export path of the old SaveLegacy is separate from this newer save path.

The persistent names of built-in blocks are fixed in the explicit table in Content/LegacyBlockIds.cs. Renaming a CLR enum does not change the save IDs.
