# Event-driven falling blocks

Gravity applies to the built-in sand (Sand), red sand (RedSand) and gravel (Gravel). It follows the property in the [official Minecraft sand article](https://www.minecraft.net/zh-hant/article/block-week-sand) that sand falls when it has no support. The constants and work budgets below are the falling profile adopted by BlockCircuit, and it does not claim to match the original's full falling rules bit for bit.

## Registry property and ticks

The default of BlockInfo.AffectedByGravity is false. The default Registry registration sets it to true for the three kinds above. Mod blocks can choose falling with the same property, and their persistent ID and JSON block state are kept through moving, saving and restoring.

World.FallingBlocks is a FallingBlockSystem. It advances at World.Tick's fixed 20 TPS and does not use render FPS for physics time. A block change registers that cell and the cell just above as candidates, and when a chunk arrives the candidates inside it are registered. It does not scan every resident block each tick. Candidates are de-duplicated with a HashSet and a queue.

| Item | Value / default budget |
|---|---:|
| Gravity | vertical speed decreases by 0.04 block/tick per processing tick |
| Vertical damping | ×0.98 after moving |
| Maximum fall speed | 3.92 block/tick |
| Active falling blocks limit | 4,096 |
| Pending candidates limit | 1,000,000 |
| MaxScheduledChecksPerTick | 512 candidate checks |
| MaxActiveUpdatesPerTick | 256 active falling updates |

The vertical calculation order is speed decrease → path check and move → damping. The unit of speed is the movement per 50 ms processing tick, not distance per second. When there are more active blocks than the budget, a round-robin index spreads them over later ticks, so under heavy load each block's progress can be delayed.

## Start, movement and landing

If the cell below is passable, the block moves from its original cell into the falling state. A FallingBlock has Id, PersistentId, runtime Block, Position, PreviousPosition, VelocityY and Data. X / Z are the cell center and Y is the bottom height of the block. The previous / current positions can be used for render interpolation.

Air, wires and levers count as passable cells. Each cell on the descent path is checked so that a fast fall cannot pass through a one-block support. Active falling blocks in the same column also do not overlap, because the top face of the block below acts as the support surface.

The landing cell must be empty before the block turns back into a static block. A block placed at the same time is never overwritten; landing is retried in a limited range above. If a wire or lever is in the landing cell it is recovered through the existing mining path and the count and circuit state are updated. The World's block-change path is used to update circuits, chunk meshes and the save-dirty state.

The host can defer a landing that overlaps a player with CanLand(Cell). Moving through World is not a crafting action that consumes materials from the inventory or creates new block counts.

So that only one representation is ever seen even if an event listener saves during the move, the active state is created first when starting and then the original block is removed. When landing, it is removed from the active state, the block and payload are placed, and then the change event is notified. A duplicate move while an edit transaction or an undo is in progress is also rejected.

## Chunk borders and holding

The availability of the start, descent and landing cells is checked. The system never proceeds into an unloaded column or by turning an unknown mod block into another block. If a needed column is not ready, or the original ID is not in the Registry, the state is kept and waits. Loading the world with the mod registered again lets it continue with the original ID and data.

PinnedChunks includes the current position and the section below it. WorldStreamer does not release these columns before the active fall ends. When a chunk arrives, border candidates are registered again so a waiting block can continue. Below Y=0 a preserving floor applies so a block cannot vanish into infinite empty space.

The practical range of falling coordinates is about ±1,000,000 blocks in X / Z. The coordinate validation of this system is separate from the real player's movement and placement height limits; the current generation height of new terrain follows [streaming.md](streaming.md).

## Saving and restoring

FallingBlockSaveState v1 has Active and Pending. An active record stores the GUID, persistent string ID, current / previous position, velocity and the cloned JSON data. The pending candidate cells are kept as well.

The v4 world manifest and the v3 ExportSnapshot include this state. Before restoring, the version, counts, duplicate IDs, coordinates, finite velocities, overlaps in the same column and duplicate pending cells are validated. If that fails the active world is not changed. Uninstalled mod IDs are kept and never forced into static blocks.

Preservation between the static original, the active state and the landing result, and modification / unloading / re-entry during a save, must be confirmed by regression checks. Results and costs follow the final validation record.

## Current scope

This implementation is a dedicated state system for falling blocks. It is not the general entity, item drop and health system of Phase 09. Fall damage, suffocation damage, per-tool drops and interaction with water and lava are not included. If a player blocks the landing position, the block waits instead of applying damage.

In the real game the interpolated falling position is drawn with the existing block atlas. A falling column is kept pinned from prepared terrain, and a vanished mod or state outside the supported height waits with its data preserved. See the [Phase 04 validation record](validation/phase04/README.md) for the detailed verification and CPU measurements.

With a large number of falling blocks the default active update budget of 256 is cycled, so the progress of individual blocks can be delayed. Under a 512-block load all of them landed in 117 ticks, and count preservation was checked at every event. General entity lifetime, crushing damage and item drop entities belong to the later Phase 09.
