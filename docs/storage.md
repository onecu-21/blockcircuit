# Chunk save format and lifetime

The save API of Phase 03 uses .NET 10, 16×16×16 chunks and [Registry persistent IDs](registries.md). World.Save writes a v4 manifest and chunk files, and World.Load reads v1–v4. ExportSnapshot remains as a single-file v3 export.

## File layout and ownership

For example, if the save path is world.json, the following are treated as one save bundle.

~~~text
world.json                      current v4 world manifest
world.json.bak                  previous manifest, recovery candidate
world.json.chunks/
  -1_0_0-<32-digit GUID>.json    immutable chunk generation file
  0_0_0-<32-digit GUID>.json
world.json.lock                 lock file opened exclusively while saving
backups/
  world-legacy-v2-<GUID>.json    copy kept before migrating an old file
~~~

Chunk files are written under new names and never overwrite an existing generation file. The manifest specifies the file name and SHA-256 to use for each coordinate. The .bak refers to files in the same .chunks directory. When copying, moving or backing up, do not move only the manifest: keep the .chunks directory and the .bak together. If you rename the file, the referenced directory name must be moved to match. A session backup made when creating a new world can also have its own separate chunk directory at that save path.

ChunkSaveStore.Save(world, path, position, yaw, pitch, checkpoint?) does the actual saving. World.LastSaveReport provides WrittenChunks / ReusedChunks / RemovedChunks / MigratedLegacy. If the save location or the manifest Generation changes, earlier files are not reused. A concurrent save to the same path is rejected by the FileShare.None lock of the .lock file. The mere existence of a lock file on disk does not mean it is in use.

## v4 manifest and chunk JSON

| Manifest field | Meaning |
|---|---|
| Version / Generation | 4 and the save generation GUID |
| Seed / TerrainVersion / TickCount | world generation info and non-negative elapsed ticks |
| Position / Yaw / Pitch | player and camera state |
| Counts | non-negative counts by persistent ID; unknown IDs are kept too |
| Chunks | File, Sha256 and SwitchSignature references per coordinate, with no duplicates |

| Chunk field | Meaning |
|---|---|
| Version / Coord | chunk format 1 and the chunk coordinate that matches the manifest |
| Palette | array of namespace:path strings with no duplicates, 1–4,096 |
| Cells | array of 4,096 int palette indices |
| Switches | real lever cells that are on inside that chunk |
| BlockData | opaque JSON data per non-air cell of that chunk |

A chunk array index is (localY * 16 + localZ) * 16 + localX. The cell coordinates in Switches / BlockData are world coordinates, not local ones. SwitchSignature is the sorted list of active lever positions and detects changes even when the public Switches collection is modified directly. Circuit Power is not saved and is recomputed after loading.

Loading validates the SHA-256 of every referenced file, coordinate and name agreement, array length / index, ID duplication, counts, and lever and payload positions. File names are restricted to a coordinate and GUID so a manifest cannot specify an arbitrary path. Metadata reads are limited to 64 MiB, an individual chunk to 32 MiB and the number of chunk references in a manifest to 1,000,000. These limits are not targets that guarantee real operating capacity.

An unknown block is displayed / collides as Stone while keeping its original persistent ID and JSON. Missing counts are kept separately and restored after re-registration. A currently registered ID missing from the Counts of v3 / v4 has count 0. The initial grant of extra content for v1 keeps the existing migration rule.

## Coordinates and the current game range

ChunkCoord.FromWorld uses floor division also for negatives and ToLocal returns 0–15. For example X=-1 is chunk -1 / local 15, X=-16 is chunk -1 / local 0 and X=-17 is chunk -2 / local 15. The per-axis chunk coordinate range is -134,217,728 to 134,217,727 and the Origin multiplication is checked. World cells are 32-bit integers, so all 16 local cells of a chunk fit in the integer range.

World.Get / low-level Set and chunk saving handle negative cells and cells outside the old area. At Phase 03 time, terrain generation, public player Place and the player collision / camera boundary kept the existing 40×28×40 play area, and Phase 03 did not implement infinite streaming (that came in Phase 04; see [streaming.md](streaming.md)). Even when a coordinate is inside the integer range, the far-distance precision of float-based rendering and real memory and disk limits are separate matters.

## Chunk lifetime and job tokens

ChunkLifecycle defines the states Unloaded → Loading → Generated → Meshing → Ready → Unloading. An ordinary resident Chunk starts at Generated, and the Begin methods for load / mesh / unload jobs return an increasing token for that job alone. CompleteLoading / CompleteMeshing / CompleteUnloading apply a result only when the current active token and the expected state match.

- Cancel returns to the stable state before the job and invalidates the previous token. Cancelling a load goes to Unloaded, cancelling meshing to a retryable Generated, and cancelling an unload back to the previous Generated / Ready.
- Fail goes through the same cancel path and records the failure in LastError. Starting a new job or completing normally clears the error.
- Invalidate returns a changed resident chunk to Generated and also invalidates an in-progress mesh token. Invalidating in the Unloaded / Loading states is rejected.
- Retire of a removed chunk cancels in-progress work and completes Unloading → Unloaded. A stale completion token that arrives late is rejected.

BlockRenderer wraps the real mesh generation / upload in BeginMeshing / CompleteMeshing and calls Fail on failure. The CPU chunk state Unloaded and the moment the GPU buffer is released are separate. The GPU cache is released when the rendering thread detects chunk removal / store replacement or when the renderer is shut down. The synchronous save load of that time created verified resident chunks; the asynchronous loading queue and far-distance unloading belong to Phase 04.

## Separating mesh change from save dirty

Chunk.Revision is for mesh invalidation and also increases for neighbor-face changes and circuit appearance changes. Chunk.ContentRevision / IsDirty and ChunkManager.DirtyCoordinates track changes of persistent data. A simple face-neighbor invalidation never makes that neighbor chunk be written to disk again.

- A real block change, cell JSON and lever state mark that content dirty.
- A no-op write of the same block, or just a mesh refresh for display, does not raise the content generation.
- Removing the last block / a whole chunk also leaves a per-coordinate dirty record so it can be removed from the previous save reference.
- MarkSaved(coord, capturedRevision) clears dirty only when the current content generation matches. A later edit during a save, or regenerating a chunk at the same coordinate, is never erased by an earlier completion notice.
- After installing a verified load, MarkAllSaved marks the read state clean.

Saving first verifies every chunk the previous manifest referenced by size and SHA-256 to decide whether replacing the healthy backup is acceptable. This verification also applies to currently dirty chunks, and clean files are reused based on this result. If verification fails, new files are written from the current in-memory chunks and the healthy recovery manifest is protected. Only changed chunks are written as new files. Manifest metadata such as Counts / player / time is written on every save. When saving to another path, or when another generation is found, the whole current state is written again. The low-level save API and world changes are used on the same owner thread and this is not a feature that guarantees a concurrently mutating world snapshot.

## Commit order and failure handling

1. Check the player / save metadata and acquire the save lock.
2. Capture the content generation and state of each current chunk. Select the clean files to reuse and write the changed chunks to new unique files.
3. Write each new file in UTF-8, call Flush(true), then replace / move. Record the file's SHA-256 in the new manifest.
4. If migrating a v1 / v2 / v3 path, copy the original file to backups. A backup failure stops the commit of the new manifest.
5. Write the new manifest to a unique temporary file and commit with File.Replace for an existing path and File.Move for a path saved the first time. The healthy previous manifest is kept as .bak.
6. Only the successful generation is marked dirty-complete and LastSaveReport is updated. The chunk files needed by the current manifest and the .bak are kept, and unique files that are no longer referenced are cleaned up.

If a failure happens before the manifest commit, the chunk files created by this save are cleaned up and the previous save reference is kept. A cleanup error does not turn an already successful save into a failure. Orphan chunks left by a forced kill can be cleaned up by a later successful save. Chunks referenced by the current manifest or .bak are never cleaned up.

The SaveCheckpoint.ChunksWritten and BeforeManifestCommit callbacks are check boundaries that inject deterministic I/O failures. A callback exception runs the commit-failure path. These callbacks are not a mod's general world-edit event or a background save API.

File data Flush and atomic name replacement are used, but power-failure durability on every file system and a directory fsync are not guaranteed. Chunk writes and the manifest replacement are synchronous I/O. Asynchronous work and per-frame work budgets are covered in Phase 04.

## Recovery and migrating old files

World.Load validates the current manifest and all chunks in a separate temporary state. If that fails it validates path.bak together with the chunk directory of the same save. Only a successful state is installed as the active world, and if both fail the existing active world is kept and the causes are passed along in an InvalidDataException. LastLoadRecovered tells whether the .bak was used. Recovery reading does not overwrite the original files immediately. The next save after recovery never overwrites the healthy .bak with the damaged current manifest and writes a new chunk generation. The same protection applies when the current manifest JSON is healthy but its chunks are damaged.

Loading v1 / v2 / v3 is still supported. The next World.Save writes v4 and keeps the old original. The v3 single file of ExportSnapshot exports the cells of the existing area as Cells, and the non-air cells / IDs / JSON / lever states outside it as an optional ExtraCells array. SaveLegacy v2 refuses to export if there are extension IDs, payloads, unknown counts or cells outside the area.

The verification results and real performance / memory results follow the [Phase 03 validation record](validation/phase03/README.md) and the roadmap status. This document alone does not claim that tests passed or that Phase 04 features are complete.

The 32 MiB chunk and 64 MiB manifest / snapshot limits are checked on both save and read. Symbolic links and reparse points on chunk directories / files are not supported. The low-level ChunkManager.Set / Remove also invalidates the block data and lever state linked to the world, so stale mod data is not restored even if a chunk is regenerated after deletion.

## Phase 04 streaming and falling-block extension

IsStreaming / GenerationVersion / KnownColumns / FallingBlocks were added to the v4 manifest as optional fields. For old files the default is a finite world and an empty falling state. Terrain versions 0–3 are read together. GenerationVersion (2 or 3) decides the generator used for new areas. A streaming load keeps the references and decodes only the chunks that will be resident on a worker thread. Unloading is distinguished from logical deletion, and saving preserves unloaded references and known empty columns. The owner thread captures only a bounded dirty DTO per frame, and decoding / file writing / hash verification / manifest replacement are done on a worker thread from a detached snapshot. The original content generation is checked when a save is acknowledged.

The original active and pending falling blocks are saved as well and validated before installing. An explicit Save / Load / export / switch to a new world clears the ownership of in-progress saving and loading so a stale result never overwrites the new session. Reading and validating the whole manifest, an explicit full export and the Flush on exit are synchronous work, and we do not claim that synchronous calls cause no frame delay.

## Phase 05 slot inventory

The optional ItemInventory of v3 / v4 keeps slots, crafting inputs, the cursor, the migration overflow reserve and dropped pickups. Counts is the total of owned counts and excludes pickups. Their agreement and the stacks, arrays, GUIDs and positions are validated before installing. The first slot save leaves a separate backup of the original v4 metadata. A v2 with the old 180 counts is read as well. The detailed contract follows the [inventory document](inventory.md).

## Multiplayer player records

The optional NetworkPlayers of v3 / v4 keeps, keyed by the SHA256 hash of the private connection profile, the public ID, name, personal inventory / crafting, cursor and last position / view. There are at most 128, and profile / counts / position / duplicate public IDs are validated before replacing the active world. Asynchronous saves and the portable backup copy them separately too. The host's belongings are saved in the existing ItemInventory, guests' belongings in NetworkPlayers and shared pickups in ItemInventory.Drops. A client's temporary replica world is never saved to a personal world.json. The original connection token is in the client's multiplayer-profile.json and differs from the public avatar ID on the network. Follow the [multiplayer contract](multiplayer.md).
