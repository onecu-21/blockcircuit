# Block Circuit engine notes

> Several sections below are historical records written at the time (OpenGL / raylib, .NET 8, a finite 40×28×40 world, 20-tick additions of October 2026). The rendering layer is now Vulkan and the world streams; the current contracts are in `docs/`. Each section says what it records.

## Scope of this implementation

P0 was the stage that improved the world storage structure, mesh generation, GPU cache and block-selection raycast of the 178-block game. This additional development adds a fixed-tick simulation, incremental circuit calculation, edit history, flight and settings on top of it. The play area is kept at **40×28×40** and the chunk size at **16×16×16**.

| Stage | Scope | Status |
|---|---|---|
| P0 | chunk storage, change tracking, cached GPU meshes, greedy merging, frustum culling, DDA, verification and instrumentation | existing implementation kept |
| P1 | chunk streaming around the player, spreading generation work, infinite world | later stage; not implemented (done later in Phase 04, see [docs/streaming.md](docs/streaming.md)) |
| P2 in this scope | fixed 20 ticks and signal updates of the affected circuit networks | this additional development |
| Gameplay | undo / redo, flight with collision, circuit debug, saving settings and hotbar | this additional development |

Chunk addresses and the internal store also support negative coordinates, but the game's movement / placement range is not widened. The circuit parts are lever, wire and lamp. New parts such as repeaters and pistons, and streaming of an infinite world, are not part of this scope.

## Fixed ticks and player physics

`Program.cs` selects the run mode, and the game loop and screens are split into `Core/Game.cs` and per-feature partial classes. `Core/GameClock.cs` runs **20 ticks per second** from accumulated time, independent of render FPS. The input time of one frame is capped at 250 ms and catch-up ticks at 8. The excess time is discarded and recorded in `DroppedSeconds`, so a long stall never runs a lot of simulation at once. Pausing, the library, settings and loading a world reset the accumulated time.

`Physics/PlayerBody.cs` calculates walking, gravity, jumping and flight at a fixed time step without using input or graphics APIs. `Physics/CollisionSystem.cs` compares the player's movement segment with blocks and resolves collisions in X, Z, Y order. Toggling flight keeps collision with walls, floors and the world boundary, and gravity is not applied while flying. The height limit is `World.Height + 8` measured at the foot position.

Placing, mining, lever actions and edit-history commands are processed in the simulation tick. **F3** shows tick and mesh statistics and **F4** shows circuit state and signal strength.

The current .NET 10 based 20 TPS physics profile, input buffer and verification results are in [docs/physics.md](docs/physics.md). The older .NET 8 measurements below are kept as the results of that time.

The current Registry, integer block IDs and chunk storage follow [docs/registries.md](docs/registries.md) and [docs/storage.md](docs/storage.md). The P0 storage structure and old measurements below are records of that time.

## Circuit network cache and change events

`Circuits/CircuitSystem.cs` caches the adjacency of levers, wires and lamps and the sets of connected parts. Block changes and lever toggles are recorded as events and only the affected networks are evaluated. If only a lever changes, that connected set is re-evaluated, and if adding / removing a part changes the connection structure, the related existing sets are split or merged. Several block events in the same processing window are applied based on the final block state.

A connected set includes face-adjacent circuit parts, but **a lamp is a terminal that does not pass the signal on**. The existing rule is kept: a powered lever emits strength 15, which drops by 1 per wire or lamp. Power changes are applied only to the related cells, and the chunks of cells whose real strength changed are marked for refresh.

Unrelated ordinary block edits do not recompute the circuit network. After world generation, loading, and directly modifying public state from outside, use the full `Rebuild` path. So an edit inside one big network may evaluate the whole network; the unit of work is the **affected connected set** rather than an individual wire.

F4 shows the number of networks, number of parts, the networks / cells updated recently, pending events, the signal of the part you look at and the number of edit-history entries. It annotates nearby parts with signal values, and the network ID in the debug view is not a saved identifier.

## Edit history and settings

Up to **128 transactions** of successful mining, placing and lever toggles are kept. Wires and levers recovered together when their support is mined are included in the same transaction, and the block / lever state and the inventory count changes are undone together. A new edit clears the redo history, and a successful world load resets both. Failed actions are not recorded. The history lives only while running.

Undo / redo first checks the whole change. If the block to restore overlaps the player, or the inventory count or the current cell state does not match, nothing is applied. When a tool or test changes real blocks with the low-level `Set`, the history is reset so conflicting history is never replayed.

`Core/GameSettings.cs` saves the FPS limit, field of view, mouse sensitivity, draw distance, the 9 hotbar slots and the selected slot to `settings.json`. It checks value ranges and replaces an invalid hotbar slot with that default slot. Unreadable settings or an unsupported version are handled with defaults and a notice, and the first run without a settings file uses the defaults. Saving writes a temporary file and then replaces.

Changes in **F10** apply immediately and **SAVE** records them so they persist to the next run. Ctrl+S and a normal exit also save the world and settings. The world, settings and `game.log` are in the same user data folder. `Core/GameLog.cs` appends one line per UTC time, event and message, and handles failures so that a log write failure never stops the game.

## World storage and change tracking — P0 record

- `World/ChunkCoord.cs`: converts a world coordinate to a chunk address and a local coordinate 0–15. Negatives use floor division.
- `World/Chunk.cs`: allocates a 4,096-byte block array only for non-empty chunks. Removing the last block frees the array.
- `World/ChunkManager.cs`: manages non-empty chunks as a sparse dictionary and bumps the revision of a chunk where a real change occurred.
- `World.cs`: manages the game's finite area, terrain, inventory, circuits and the save file.

Changing a block marks that chunk for refresh. Changing a block on a chunk face boundary also marks the existing neighbor chunk that shares the face. At edges or corners, all the applicable face neighbors are marked, and diagonal chunks are not included. Setting the same block again does not change the revision. Removing a chunk itself marks its six face neighbors for refresh.

Mesh generation reads the chunk and its neighbors one block thick around it. So hidden faces between chunks are not generated twice, and mining a boundary block also refreshes the newly exposed face of the next chunk. When a lamp's power state changes, the appearance of the chunk the lamp belongs to is refreshed as well.

## Mesh generation and drawing — P0 record

`Rendering/ChunkMesher.cs` generates CPU meshes without a graphics context. After removing hidden faces it merges adjacent faces of the same material into rectangles. The merge key includes block ID, texture variant, face direction, brightness, transparency attributes and power state, so faces with different appearances are not merged.

The UV of a merged face is stretched in block units, and the shader repeats the matching tile of the texture atlas, so the pattern repeats every block even on a large face. Opaque and translucent meshes are cached separately. Wires and levers are handled as a small dynamic list of models.

`Rendering/ChunkMesh.cs` keeps the chunk's GPU buffers. Only chunks whose revision changed rebuild their CPU mesh and send it to the GPU. A change within the existing capacity reuses the same buffer and a bigger buffer is allocated only when the capacity is exceeded. When the active vertex count of a mesh becomes 0 the capacity is kept for rewriting but drawing and upload are skipped. The owned GPU mesh is released on chunk removal, world replacement and renderer shutdown. GPU work is done on the rendering thread.

`Rendering/FrustumCuller.cs` compares the camera's six planes with the chunk bounding boxes and skips drawing of chunks outside the view. Chunks that intersect the view boundary are kept.

Translucent chunks are drawn from far to near of the camera. **Faces inside a chunk are not re-sorted by depth every frame**, so the display of transparency can be inaccurate in complex structures where glass overlaps. Separating opaque / translucent meshes and sorting chunks is the current scope.

## DDA block selection

`Physics/VoxelRaycaster.cs` computes the points where the ray crosses the next voxel boundary instead of sampling at fixed intervals.

- The input direction is normalized, so the unit of range is world distance.
- The start cell is the floor of each coordinate. If the start cell is a block, both `Hit` and `Previous` return the start cell.
- Starting in a negative direction from an integer boundary moves to the next cell at distance 0.
- When the ray crosses several axis boundaries at once, each intermediate cell is checked in **X → Y → Z** order. This keeps `Previous`, the placement target, face-adjacent to the colliding cell.
- A boundary exactly at the end of the range is included, and cells beyond the end are not checked.
- A zero direction, non-finite input and a range of 0 or less are treated as no collision.

## Save compatibility — P0 record

When saving, the existing **40×28×40 array snapshot** is made from the chunks, and when loading, the validated array is converted into the chunk store. The runtime chunk structure is not exposed in the save file as it is.

The existing v1 / v2 save format and block IDs are kept. For v1, the existing terrain, circuits and counts are kept and the 170 new blocks are given 128 each, while v2 block counts are restored as they are. The newly saved format is v2. If loading fails the existing world is kept, and on success the previous world's GPU cache is replaced and the edit history reset. The hotbar and selected slot are kept in the separate `settings.json`. (The current save format is v4; see [docs/storage.md](docs/storage.md).)

## Verification and instrumentation

```bash
dotnet build -c Release
dotnet run -c Release -- --self-test
dotnet run -c Release -- --engine-tests
dotnet run -c Release -- --gameplay-tests
dotnet run -c Release -- --benchmark
dotnet run -c Release -- --circuit-benchmark
dotnet run -c Release -- --engine-smoke-test
dotnet run -c Release -- --gameplay-smoke-test
```

The 45 existing checks of `--self-test` cover game rules and save compatibility. The 41 checks of `--engine-tests` verify engine rules without a graphics window: chunk coordinates and border refresh, mesh generation and merging, culling, DDA and chunk save restore. The 48 checks of `--gameplay-tests` verify the fixed time step, collision / flight, undo / redo, circuit calculation and the settings file. **134 checks in total passed.**

`--benchmark` runs CPU mesh generation and repeated editing and produces **`benchmark-results.json`**. This result compares CPU work and mesh size in that environment. It does not mean real GPU FPS, frame latency or large-scale streaming performance.

`--circuit-benchmark` measures the circuit calculation load and produces **`circuit-benchmark-results.json`**. It is a CPU measurement comparing the update range and amount of computation of circuits.

`--engine-smoke-test` needs a real graphics context. It checks that a still scene neither rebuilds meshes nor transfers to the GPU, that interior / border edits update the needed chunks, that a lamp power change updates the mesh, and that chunk removal and world reloading release GPU resources. The result is recorded in **`engine-smoke-results.json`**.

`--gameplay-smoke-test` checks, on the game screen, placing queued into a tick, undo / redo, lever and lamp power, flight with collision, pausing on the settings screen and restoring the hotbar settings. It produces **`gameplay-smoke-results.json`** and **`gameplay-preview.png`**, and smoke tests never load or save the user's world or settings.

While running, **F3** turns the engine debug info on or off. The chunk, mesh and upload statistics let you compare the work of a still scene and right after an edit. Measurement results differ by environment.

## Circuit and gameplay measurements — 2026-10-11

On .NET 8.0.31, **60 independent circuit networks** were built and one lever was toggled repeatedly. Each network has 1 lever, 4 wires and 1 lamp, and all levers are on at first. After a warm-up run, the **median of measuring 200 toggles 5 times** is as follows. The original is in [circuit-benchmark-results.json](circuit-benchmark-results.json).

| Item | Update of affected network | Full BFS of the independent reference |
|---|---:|---:|
| CPU time of 200 toggles | 1.2566 ms | 49.7496 ms |
| Managed allocation of 200 toggles | 351,240 B | 4,792,040 B |

The incremental measurement includes the edit-history handling of `World.Toggle`, and the reference measurement does a full BFS independent of the power toggle. In 1,000 toggles there were **1,000** network updates and **0** for unrelated stone edits, and the final power result matched the reference. This value is a CPU measurement for that circuit layout and does not mean an FPS improvement rate.

The visited-cell counters in the JSON are defined differently. The incremental method counts the cells of the affected set including lamps and off levers, and the reference BFS counts the powered / wire cells taken from the queue. So the reduction rate of visited cells in the report is not interpreted as an exact reduction of CPU work.

**9** real OpenGL gameplay checks passed over **90 frames and 75 fixed ticks**. They confirmed placing and count deduction, undo / redo, lamp power restoration, flight with collision, simulation stop on the settings screen and hotbar save restore. The result is in [gameplay-smoke-results.json](gameplay-smoke-results.json).

The GPU engine check also passed again. In 118 still frames out of 125, mesh generation and GPU upload were 0, and only the needed chunks were refreshed on interior edits, border edits and power changes. GPU resource release at chunk removal, world reloading and shutdown was also confirmed.

## P0 baseline measurements — 2026-10-08

Below are the **baseline measurements at the time of the P0 engine implementation**. They do not represent the performance of later circuit and gameplay changes. 10 chunks of the default terrain were measured on Debian GNU/Linux 13 and .NET 8.0.31, and the CPU values are the **median of 5 measurements** after a warm-up run of each method. The original numbers are in [benchmark-results.json](benchmark-results.json).

| Item | Per-face mesh | Greedy mesh |
|---|---:|---:|
| CPU mesh generation | 6.547 ms | 4.990 ms |
| Managed allocation | 4,402,008 B | 1,469,760 B |
| Rectangles | 7,768 | 2,432 |
| Vertices | 46,608 | 14,592 |

The number of rectangles **decreased by 68.69%**. This compares whether merging was used by the CPU mesh generator of that time, and is not an FPS comparison with the earlier game. Times differ with hardware and environment.

In the CPU cache check, mesh generation was 0 during 300 still refreshes, an interior edit refreshed 1 chunk and a border edit 2 chunks. With 2,000 edits from a fixed seed and 20 fresh full-mesh comparisons, all matched. The cached mesh generation then happened 358 times in **286.2 ms**, including the full regeneration and match verification time.

The real OpenGL check of **125 frames** also passed. In the 118 still frames recorded in [engine-smoke-results.json](engine-smoke-results.json), mesh generation and GPU upload were both 0. Interior edits, border edits and lamp power changes refreshed 1, 2 and 1 chunks respectively, and edits of the same size reused buffers with no additional GPU allocation. All 21 GPU meshes allocated during the check were released and 0 VBOs remained after shutdown.

The byte arrays of the old flat-array terrain and the chunk terrain also matched. The regression reference SHA-256 is `48563C0F5486EC9E67CC186343958F2EFD814D21A25BF78921816DF12E4525D7`.

## Packaging

`package.py` collects the C# files in subfolders, including `World/`, `Physics/`, `Rendering/`, `Circuits/`, `Tests/` and `Core/`. The generated `bin/`, `obj/` and `dist/` are excluded from source collection. The source ZIP includes the three existing preview PNGs and the existing `engine-preview.png` and `gameplay-preview.png`. Both ZIPs get the latest README, this document, licenses and the existing `benchmark-results.json`, `engine-smoke-results.json`, `circuit-benchmark-results.json` and `gameplay-smoke-results.json`. The ZIP files replace the old distribution after an integrity check. (Releases are now built by CI; see [docs/releases.md](docs/releases.md).)

## Graphics and natural terrain follow-up

Directional light, distance fog, a sky and seed-based natural terrain were added. In F6 you can back up the existing world and then create new terrain. The generation method, verification scope and research sources are in [GRAPHICS-TERRAIN.md](GRAPHICS-TERRAIN.md). 189 checks, the existing 134 plus 55 terrain and backup checks, passed in Windows / Linux CI, and the Linux real OpenGL check passed too.

## Minecraft default controls compatibility

E inventory, right-click use / place, Ctrl and W twice to sprint, Shift sneak / flight descent, Space twice for flight, 1–9 hotbar, F2 screenshot and F5 view switching are supported. The old 8-slot settings are migrated to the new 9 slots. Sneaking lowers the body height and view, does not stand up under a low ceiling and limits movement near ground cliffs. The third-person camera shortens its range so it does not pass through walls and glass.

The additional headless checks are 13 input gestures, 15 sneaking, 10 camera and 2 settings migration checks. `--controls-smoke-test` runs the 9th slot, the three views, the inventory and the player avatar rendering path in a real graphics environment and records 8 integration verdicts.

## Phase 04 streaming and falling blocks

The real game now uses [chunk streaming](docs/streaming.md) and [falling blocks](docs/falling-blocks.md). The P0 mesh description and the old performance tables are kept as records of that time. The latest 525 checks, 8 OpenGL modes, 120 s stability and the performance originals follow [Phase 04 validation](docs/validation/phase04/README.md).

## Phase 05 inventory and crafting (2026-11-05)

The real game uses 36 slots (9 hotbar included), crafting inputs, a cursor and a migration reserve. The crafting table, sticks, 34 JSON recipes, mouse move / split / drag / Shift-click and Q dropping with delayed pickup are wired up. v3 / v4 slot saving and a backup of the original v4 migration are provided. 588 checks each in Debug / Release and 9 OpenGL modes passed. The contract is in [inventory](docs/inventory.md), and the measured CPU / allocation and screens follow [Phase 05 validation](docs/validation/phase05/README.md). The physics and lifetime of general item entities are left for Phase 09.

## IP multiplayer (2026-11-05)

Direct F8 connection was implemented at the user's additional request. It supports 1 host + 8 guests, host-approved edits, personal belongings / crafting, replication of columns of interest, avatars, reconnect saving and returning to the personal world. 651 checks each in Debug / Release and 10 OpenGL modes passed. The real host + 2 client CPU, wire transfer amount, menu ticks, count preservation and resource shutdown are recorded in the [multiplayer validation](docs/validation/multiplayer/README.md). It is not the result of running over WAN / an external PC, a shipped build or remote CI. Follow the [usage guide](docs/multiplayer.md).
