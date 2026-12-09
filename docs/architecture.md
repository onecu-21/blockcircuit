# BlockCircuit architecture — Phase 00 baseline

Baseline date: 2026-11-04 (Asia/Seoul). Baseline source: 5e9823a9d45ff2ad93b86f8dd8e5b7d56f337433.
This records the state of the code before the expansion. The current time / physics / input contract is in [physics.md](physics.md), registries and the API in [registries.md](registries.md), chunks and saving in [storage.md](storage.md), current streaming and falling blocks in [streaming.md](streaming.md) and [falling-blocks.md](falling-blocks.md). Slot inventory and crafting are in [inventory.md](inventory.md), direct connection with host authority and replication in [multiplayer.md](multiplayer.md), and the current start-up and world-selection flow in [startup-ux.md](startup-ux.md). Later phases are in [roadmap.md](roadmap.md), and the original measurements in the [baseline record](baseline/2026-11-04/README.md).

> The rendering layer was later moved from raylib / OpenGL to Vulkan through Silk.NET (`Graphics/`), and a dedicated server project (`Server/`) was added. References below to Raylib-cs, OpenGL and VAO/VBO describe the Phase 00 state.

## Current start screen and world session

A normal launch starts at the title screen and never opens a save or generates new terrain automatically. `StartupFlow` verifies the Title → Worlds/CreateWorld → Loading → Playing transitions, going back, and returning after a failure. `Core/FrontendScreens.cs` and `FrontendControls.cs` draw the title, list, creation, edit, delete confirmation, loading and Esc menu. `MenuText` keeps the text-editing state separate from the native window. The Game / World tabs in `Core/NewWorldPanel.cs` take a name and the seed and Natural / Classic settings that are actually supported.

`WorldLibrary` manages the list and descriptions of worlds in the app data folder. A new save is `worlds/<GUID>/world.json` with its description in `world-info.json` in the same folder. The display name is never used as a file path, so identical names have independent saves. An old root `world.json` / `.bak` is discovered where it is. Reading the list reads only metadata and performs no terrain load or migration of the original. Opening, renaming, backing up and moving to Trash after confirmation are separate explicit actions. App settings and the multiplayer profile live in the common root.

`FrontendSession` draws the loading screen at least once and then starts file reading and world generation on a worker thread. The rendering thread takes over the prepared world and switches to play only after streaming around the spawn and the GPU meshes are ready. While waiting, game input and the normal world tick do not run. On failure the candidate world and GPU cache are cleaned up and the game returns to the selection / creation screen. Mining and placing are blocked until the mouse and Enter input used to enter is released.

Save and Quit to Title in the Esc menu releases the streamer, GPU cache and active path after a successful save. A failed save keeps the active world so you can retry. Joining by IP from the title screen creates no personal world save, and returns to the title when the connection ends. Back during connecting cancels the pending request, and a host-closed error is shown in the title connection panel. To host a shared world, first open a Singleplayer world. The actual session save authority and replication rules follow the existing multiplayer contract.

The rest below is the Phase 00 baseline, separate from the current feature documents linked above.

## Runtime and configuration

BlockCircuit.csproj uses C# / net10.0, nullable, implicit usings and unsafe. The only external package was Raylib-cs 6.1.0. Program.cs handles headless-check and benchmark arguments first and creates a Game for normal runs. Tests are command-line modes of the same executable.

| Code | Current responsibility |
|---|---|
| Core/Game.cs and partial classes | window, frame loop, input / UI, lifetime of world, player and renderer, save session |
| Core/GameClock.cs | fixed tick, accumulated time, interpolation ratio, cap on backlog |
| Physics/ | player physics separated from input and graphics, per-axis swept collision, DDA raycast, camera wall check |
| World.cs and World/ | finite world API, chunk store, terrain, saving / restoring, edit history and backups |
| BlockCatalog.cs / BlockPalette.cs | byte block IDs and static metadata, search / categories / 9-slot hotbar selection |
| Circuits/ | change events, adjacency graph, connected sets, incremental power calculation |
| Rendering/ / BlockRenderer.cs | CPU greedy meshing, frustum culling, GPU cache, procedural atlas / shaders |
| SelfTests.cs / Tests/ | checks for game rules, saving, chunks, meshes, physics and controls, and CPU benchmarks |

## Ticks and physics

At the time the real game used GameClock(60, 8). The default constructor was also 60 TPS, and the 20 TPS target was Phase 01 work. The step was 1/60 s, the input frame time cap 0.25 s and at most 8 ticks ran per frame. Excess time was recorded in DroppedSeconds and Alpha gave the remaining tick fraction as less than 1.

GameSimulation.CaptureInput applies mouse rotation on every render frame and collects movement / held state. A jump press is kept until the next tick, and placing, levers and undo / redo go into a queue. SimulationTick handles physics, actions, mining and pending circuits. Position is interpolated between the previous and current foot positions. Menus, pause and loading reset the accumulated time and pending input. Toggling flight and selecting a hotbar slot are handled in the current-frame input path.

The PlayerBody reference constants were gravity 20 blocks/s² and jump 7 blocks/s, with gravity applied first. Horizontal movement set the velocity directly, with no inertia, friction or air-acceleration model. Walk / sprint / sneak speeds in the input path were 4 / 6 / 1.3 blocks/s. These are not values verified as a precise reproduction of Minecraft Java physics.

CollisionSystem resolves swept collision in X → Z → Y order. It uses a half-width of 0.29, a standing height of 1.75, a sneaking height of 1.5 and eye heights of 1.62 / 1.27. Glass collides, while wires and levers do not. Sneaking on the ground prevents falling off cliffs with a short move that checks the support surface. Flight also collides with walls, floors and the world boundary, and the foot height limit is 36. VoxelRaycaster uses DDA with a normalized ray, and CameraRig limits the third-person camera from going through walls.

## Content and chunks

`Block : byte` served as both runtime ID and save ID. Of 180 entries in total, 178 other than air and bedrock were placeable, and the existing IDs 0–9 are fixed. There was no string persistent ID, general Registry or register / freeze lifecycle yet.

The valid range of World was X/Z 0–39 and Y 0–27. Get outside the range returns air and Set is ignored. ChunkManager itself supports negative coordinates, but the World, collision, camera, generation and save paths were finite.

- Cell is a 32-bit integer coordinate, and the player and rendering use float Vector3.
- ChunkCoord provides 16³ chunk addresses with floor division and 0–15 local coordinates. Tests for negative boundaries already exist. Multiplying an arbitrary chunk address into Origin has no separate overflow check.
- A Chunk allocates its 4,096-byte array only when it has non-air cells, and frees the array when the last block is removed.
- ChunkManager owns a sparse dictionary and a global increasing revision. A real change invalidates that chunk and the existing face-neighbor meshes. Empty chunks are removed.
- World.Blocks is a 44,800-byte flat snapshot for saving and compatibility. Changing the returned array cannot change the live state.

The revision is for mesh invalidation and is not a save dirty flag. There was no chunk state machine, per-chunk disk saving, task cancellation or streaming yet. The collections do not guarantee concurrent reads and writes.

WorldGenerator creates terrain, caves, ores and trees from seed-based noise and coordinate hashes. At the time it generated the whole finite world synchronously, with a global height array and spawn flattening. A new normal game used natural terrain with seed 2026, while `new World()` defaulted to the old terrain with seed 731 for compatibility checks. Infinite generation needs continuity across borders and an ownership design for trees that cross chunks.

## Editing, circuits and inventory

World records placing, mining and levers as transactions, and EditHistory keeps up to 128 cell-state and count differences. All cells, counts and player overlaps are checked before replay, so a rejected undo is never partially applied. A real change from a low-level Set clears conflicting history.

CircuitSystem caches a block / lever event queue, a face adjacency graph and connected sets. A power toggle evaluates only that set, and part edits split or merge the related sets. Ordinary terrain edits do not recompute the circuit network. A lever signal is 15 and drops by 1 per wire or lamp, with the lamp as the terminal. Cells whose power changed invalidate their mesh. After generation, loading or directly modifying public state, use Rebuild. This is a circuit-only event, not a public general Event API. There are no scheduled ticks, directional parts or pistons yet.

The inventory was an int[180] of counts by block ID. At start every placeable block was given 128. The 9-slot hotbar was a list of block choices and not item-stack slots. There were no 36 slots, stack limits, crafting or drop entities yet.

## Rendering and GPU lifetime

ChunkMesher reads a chunk plus a 1-block halo and does hidden-face removal and greedy merging. Faces that differ in material, direction, texture variant, brightness, transparency or lamp state are not merged. It returns opaque and translucent CPU meshes and small circuit-model coordinates. There is fixed per-direction brightness and a bright appearance for glowing materials, but no propagated skylight or blocklight.

BlockRenderer.DrawWorld performs both CPU mesh generation and GPU upload on the rendering thread. It refreshes when a chunk object or revision changes. Replacing the ChunkManager releases the whole cache and removing a chunk releases its cache on the next draw. Because changed meshes are built before culling, off-screen changes also cause CPU work. Distance culling does not unload the cache.

ChunkMesh owned three VBOs (position / UV / color) and a VAO. A change within capacity reuses the buffers, and exceeding it creates a new mesh with doubled capacity and then releases the old one. Changing to an empty mesh only sets the active vertex count to 0 and keeps the capacity. Dispose is safe to call twice. All GPU work is a rendering-thread contract that is not enforced by a runtime thread check.

On shutdown the renderer releases the cache, material map memory, the shared shader and the atlas separately. Game releases the renderer in a finally block and then closes the window / GL context. There is a cleanup path for the atlas and shader even when initialization fails. Translucent chunks are sorted back to front, but faces inside a chunk are not sorted, which limits how overlapping glass looks. The Windows OpenGL engine smoke test confirmed resource release after shutdown.

## Saving and migration

World.SaveData is saved as a single JSON with System.Text.Json IncludeFields.

| Field | Current contract |
|---|---|
| Version | read 1/2, write 2 |
| Blocks | byte[44800] as a JSON Base64 string; index (y * 40 + z) * 40 + x |
| Switches | array of cells of levers that are on; Power is recomputed after loading |
| Inventory | 10 integers in v1, 180 in v2 |
| Position / Yaw / Pitch | finite values and position bounds are validated; pitch is limited |
| Seed / TerrainVersion | optional metadata; defaults 731 / 0 when missing; terrain versions 0 and 1 allowed |

v1 allows only block IDs 0–9. On load, existing cells, levers and counts are kept and starting counts are filled in for the 170 new blocks. v2 counts are restored as they are. An invalid array / ID / count / position / version is rejected before the active world is replaced. The new chunk store is prepared before replacing, and the circuit and history are updated. There was no preservation of string IDs or original data of unknown mod blocks.

Saving writes path.tmp first and then replaces with File.Move(overwrite: true). This reduces the risk of overwriting a partial JSON directly, but does not implement a directory fsync, a normal-save backup or automatic recovery of a damaged file. WorldSession.Create saves the old world to backups/world-<UTC>-<GUID>.json before replacing it with a new world. The new-format migration of Phase 02/03 needs a backup of the old original and a retryable migration.

Game data is saved in LocalApplicationData/BlockCircuit. A separate settings.json v1 stores FPS / FOV / sensitivity / distance / hotbar / selected slot and migrates the 8-slot hotbar to 9 slots. Invalid settings are handled with defaults and a warning.

## Verification and remaining gaps

A total of 229 verdicts in the five existing headless commands passed in each of Debug and Release. The seven existing Release graphics modes also ran on Windows with exit code 0. CPU benchmarks and graphics originals are separated in the baseline folder. CPU time and managed allocation are not measurements of FPS, P95/P99, resident memory, GPU memory or long-run stability.

CI build.yml configured .NET 10 Release headless checks on Ubuntu 24.04 / Windows, Linux Xvfb / Mesa graphics checks and a Windows self-contained deployment. That was a review of the configuration, not the result of running remote CI. The local output was bin/x64/<Configuration>/net10.0, so verification tools must check the actual output path.

The main expansion boundaries are 60 → 20 TPS and physics rules, byte → Registry ID, finite World → chunk saving / streaming, slot inventory / crafting, propagated lighting / time, fluids, advanced circuits, entities / AI and weather. They are strengthened in the [phase order](roadmap.md) while keeping existing features and save compatibility.
