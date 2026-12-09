# Phase 04 chunk streaming

Stays on C# / .NET 10. It reuses the v4 chunk files of the existing [save format](storage.md), and distinguishes the path that loads the whole world into memory at once from the path that keeps only the area around the player. Falling blocks follow [falling-blocks.md](falling-blocks.md).

## Coordinates and generation

World.CreateStreaming(seed, registries) creates a streaming world and WorldStreamer loads the columns that are needed. ColumnCoord is an X/Z chunk coordinate and the default generated range of a column is Y=0–63, that is four 16³ chunks. The block placement range is Y=0–255.

StreamingTerrainGenerator.Version is 3. Generate(seed, coord, cancellationToken) returns an independent Block[4096] and never touches the World, input or GPU. Noise is computed from global coordinates and the seed. Trees also evaluate neighboring roots that can reach across a border and apply a global priority and a trunk-first rule, so the order of chunk generation does not change the canopy. GetBlock and SurfaceHeight are coordinate lookups on the same global field.

Version 3 has sea level 21 and a spawn plain height of 24, blending from the plain into the surrounding terrain over 48 blocks. A wide climate field separates forest, plains and desert, and mountains appear only in some regions. Ore is a small vein that stays inside a 4³ cell box. Empty cells below sea level are filled with still water, and caves are kept thickly away under lake bottoms.

Worlds made with version 2 store GenerationVersion 2, so new areas keep being generated with version 2. The output of version 2 is pinned by a hash check. Near the spawn, version 2 is a plain at height 9.

The stored Cell is a signed int and only ranges where the chunk origin fits in an int are allowed. Players and falling blocks work within about ±1,000,000 blocks of X/Z at present, considering the precision of float coordinates. The range of stored coordinates does not mean the same rendering precision at every coordinate.

An existing finite world can turn on streaming while keeping the blocks and edits of the current chunks. Columns that are already known are not regenerated. New areas use the generator of the stored GenerationVersion (2 for old ones), so a cliff or height difference can appear between the edge of the old generator and the new area. There is no migration that overwrites a whole old world with new terrain.

## Ownership and work flow

WorldStreamer.Update(player, radiusChunks) is called on the world's owner thread. It requests the columns inside a square around the player with a squared-distance priority. The default radiusChunks is 2 and the API accepts 0–8. The real game can link it to the view distance setting.

| Work | Where it runs | Default budget |
|---|---|---|
| Read and verify stored chunks, or generate new terrain | background Task | at most 2 column jobs at once |
| Apply a finished column to the World | owner thread | at most 1 column per frame |
| Capture a snapshot of dirty chunks to save | owner thread | at most 2 chunks per frame |
| Release a far column | owner thread | at most 1 column per frame |
| CPU mesh generation | background ChunkMeshScheduler | at most 2 chunks at once |
| GPU buffer update and release | render thread | renderer upload budget applies |

StreamingOptions provides MaxLoadJobs, MaxIntegrationsPerFrame, MaxUnloadsPerFrame, MaxSaveCapturesPerFrame, UnloadMargin and MaxResidentColumns. The default unload margin radius is 1 column and the resident column limit is 256, which includes known empty columns. When falling columns that must be kept and jobs fill the limit, further loading waits.

A load job receives the stored reference, seed and frozen Registry at the time of the call. The worker never reads or changes live world collections. If the player leaves the requested range it is cancelled, and even a finished job is checked again on the owner thread for whether the column is still needed. A cancelled job is not removed from the list before it really finishes, which keeps the job count limit. Failures are left in LastError and the same column is retried after a wait.

## CPU mesh and GPU resources

ChunkMesher.Capture(world, coord) copies the 18³ block halo, lamp power and circuit positions on the owner thread. The arrays of ChunkMeshSnapshot are not exposed outside and the metadata shares the frozen BlockRegistry. Build(snapshot, greedy, cancellationToken) reads only this snapshot to build the CPU mesh. The old Build(world, coord) remains as a synchronous verification path.

### Corner shadows

Each vertex of an opaque face looks at the two side cells and one diagonal cell in front of the face to decide its brightness, stored in the vertex alpha (128 / 175 / 215 / 255). It is not applied to glass or glowing faces, and glass, wires and levers cast no shadow. Only faces whose four vertex values are equal are merged. The triangles are split to avoid the darker diagonal.

Because diagonal cells are read, an edit at a chunk edge or corner also invalidates the meshes of the diagonal chunks, and placing, removing or unloading a chunk invalidates its 26 neighbors. The set of things to save does not grow.

ChunkMeshScheduler.Request keeps the chunk object, mesh revision and lifecycle job token together. CancelObsolete and TryTakeCompleted reject stale results caused by edits, neighbor border changes, world replacement, unloading and chunk regeneration. A cancelled worker is also counted in the budget until its completion or exception is observed.

CPU completion alone does not make a chunk Ready. The rendering owner calls CompleteMeshing(token) after the GPU upload succeeds. A failed upload ends that job with Fail and a discarded result with Cancel. Before the window / GL context closes, workers are cancelled and observed and the GPU cache is released. View distance and the frustum are used for drawing and request priority, and GPU APIs are never called from a worker.

## Release after saving and re-entry

If a far column has dirty chunks or deletion tombstones, saving is requested first. StreamingSaveSession captures the chunk content generation and palette data frame by frame, and copies the metadata and falling state into a detached save world. The background job serializes only this detached state and commits the files.

A save receipt comes back with the original content generation. The owner thread calls MarkSaved only for the same generation, so an edit made after the capture stays dirty and waits for the next save. A failed save reports LastError and does not release the dirty column. Memory chunks are evicted only after a successful save, and the renderer releases that GPU cache. Columns used by active falling blocks are pinned so intermediate state is not lost.

The v4 manifest gains the following information.

| Field | Meaning |
|---|---|
| IsStreaming | whether the world is a streaming world |
| GenerationVersion | terrain generation version of new areas |
| KnownColumns | generated or visited columns; also keeps the state with no blocks |
| FallingBlocks | state of active falling blocks and pending candidates |
| Chunks | persistent file references, including chunks not currently in memory |

An empty column in KnownColumns is restored as empty on load. StoredChunkReferences keeps referencing the files of unloaded chunks, so saving other columns later does not make an edit far away disappear. Files referenced during loading are protected with RetainedChunkFiles so save cleanup never deletes a worker's input file first.

An explicit save or quit observes pending saves with FlushSaves and saves the current state as well. The single-file ExportSnapshot also collects and exports unloaded stored chunks. The reading of existing v1 / v2 / v3, the backup of originals and the v4 checksum / recovery rules are kept.

## Input and current limits

Unloaded columns are not treated as empty space for movement or falling. A cell for which IsCellAvailable is false becomes a collision boundary, and landing or falling waits until that column is ready. Player collision, view and placement use the same global coordinates in negative coordinates too.

Budgets are limits on the number of items processed and not millisecond limits that guarantee the time of every frame. Owner-thread work remains in snapshot capture, applying completions and preparing the detached save state. Explicit load / save and waiting at exit include synchronous work. The real cost of the maximum radius, many edits and mass falling must be judged from benchmarks and long-run validation records.

The number of chunks, real memory and disk space are finite. Extensions beyond the height, practical coordinate limit and resident limit need a separate design. Mobs, fluids and weather of other phases are not implemented in this streaming phase.

## Connection to the current game and extra boundaries

The real Game uses streaming from new worlds on, and an old v4 lazily loads its references. The current game allows at most 512 resident columns while the API default is 256. Under memory pressure the unload margin radius is reduced so that the columns around the player are secured first. Load and save errors are delivered to game.log and an on-screen notice. GPU upload is limited to at most 2 chunks per frame on the real render thread and is refused when called from a CPU worker thread.

The autosave period is 200 ticks of 20 TPS rather than a number of render frames. The saved pose keeps yaw / pitch too. Old Y references outside the play range are preserved in the file and not loaded into resident memory. The bytes read for one stored column are limited to 16 MiB by default. Direct modification of an unloaded stored chunk is refused, so the remaining stored cells are not overwritten.

Explicit Save / Load / export and the final Flush can complete synchronously. Before closing the window or switching sessions, work is cancelled and observed so a stale completion is never published. The validation numbers and real measurements are kept in the [Phase 04 validation record](validation/phase04/README.md).
