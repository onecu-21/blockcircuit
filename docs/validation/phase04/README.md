# Phase 04 streaming and block gravity validation

Validated: 2026-11-05 (Asia/Seoul). Run on Windows 10.0.26200, .NET SDK 10.0.403 / runtime 10.0.14, Raylib-cs 6.1.0 / OpenGL. The baseline commit is `db8e213dd9cd9c36ed5e95b720933877df16e733`, and this record covers the Phase 04 working tree after it. Following the user's instruction, changes were only staged, with no commit or push.

## Results

- Columns around the player are generated and loaded by priority, and far columns are unloaded after their changes are saved. Terrain, caves, ores and trees are determined from the seed and global coordinates, with negative coordinates, column borders and re-entry supported.
- Terrain generation, chunk file reading, CPU mesh generation and save file writing run as background work. World integration and capturing the save DTO happen on the owner thread, and GPU upload / release on the render thread. Results that were cancelled or belong to an older chunk generation are not published.
- Limits: at most 2 load jobs, and per frame 1 column integration, 1 unload, 2 changed-chunk captures and 2 chunk GPU uploads. The API default resident column limit is 256 and the real game sets 512. The movement check below used a smaller limit of 16.
- Sand, red sand and gravel fall when their support disappears. The state, identifier, extension data and pending gravity handling are saved, and landings that overlap a loading border or the player wait. Block counts and inventory are preserved.
- The compatibility checks for existing finite worlds and old saves were kept. A streaming save preserves references to non-resident chunks, and an independent backup contains those chunks. Save failure, stale save-completion notices, re-modification during a save and switching to a new world were checked.

The main files are `World/StreamingTerrainGenerator.cs`, `World/WorldStreamer.cs`, `World/StreamingSaveSession.cs`, `World/StreamingWorld.cs`, `World/FallingBlockSystem.cs`, `Rendering/ChunkMeshScheduler.cs` and `Core/GameStreaming.cs`. The renderer, collision, saving, game entry path and the validation script / CI were also wired up. The behavior contract is in [streaming](../../streaming.md), [falling blocks](../../falling-blocks.md) and [storage](../../storage.md).

## Build and regression checks

Debug and Release both built with 0 warnings and 0 errors, with **525 checks passed** per configuration. The existing 397 checks were kept and the following 128 were added.

| Check | Count |
|---|---:|
| Seed, coordinates, order, parallel generation, cancel | 16 |
| Streaming collision, movement, circuit support | 16 |
| Asynchronous CPU mesh and lifetime | 25 |
| Streaming load, budgets, unload, save | 25 |
| Save integrity and contention with changes | 6 |
| Gravity, count preservation, borders, registration metadata | 27 |
| Saving, restoring, unknown content and backup while falling | 13 |

Detailed results are kept in each configuration's `*-self-test.log`, `*-controls-tests.log`, `*-terrain-tests.log`, `*-gameplay-tests.log`, `*-engine-tests.log` and `*-streaming-tests.log`.

All **8 modes** of the Release native OpenGL check (default, palette, terrain, showcase, gameplay, controls, engine, streaming) passed. The new streaming mode verified real falling rendering and background mesh completion over 150 frames / 50 ticks. GPU calls from a worker thread were rejected and the maximum of 2 uploads per frame was kept. All 7 GPU allocations were released and 0 VBOs remained after shutdown. Frame P95 16.6774 ms / P99 18.6409 ms are observations on one machine that include the 60 FPS limit wait, rendering and the assertions for the check. [Raw results](streaming-smoke-results.json)

![Falling sand and streamed terrain](falling-preview.png)

## CPU and save measurements

| Scenario | Result |
|---|---|
| Moving across 12 far-apart 3×3 column zones (measured after 2 were prepared) | 280 frames, streamer Update P50 0.2625 ms / P95 0.6963 ms / P99 0.9716 ms, max 5.8317 ms |
| Resident / job limits of the same movement | at most 16 columns, 45 chunks, 2 load jobs; per frame integration / unload / capture at most 1 / 1 / 2 |
| Re-entry after saving | 117 columns unloaded, earlier edits restored and inventory identity passed; the last explicit save wait was 86.0127 ms |
| 512 sand blocks, each falling at a different X/Z from Y48 | all 512 landed within 117 ticks, counts preserved at every change notification, inventory identical |
| World.Tick CPU time of that fall | P50 1.2516 ms / P95 1.5531 ms / P99 1.9776 ms, max 6.164 ms, total 154.4398 ms |
| Managed heap allocation of that fall | 205,504 bytes, at most 512 pending-cell checks and 256 active-fall updates per tick |

The movement measurement is the owner-thread Update time while background generation and saving run, and is not a real render FPS measurement. The GC heap was 1,248,448 bytes after preparation → 2,548,624 bytes after the movement, and the total thread allocation of the movement and the last save was 95,300,376 bytes. This includes CLR caches, measurement data and the visited-terrain index. [Streaming raw results](streaming-benchmark-results.json), [falling raw results](falling-benchmark-results.json)

The existing mesh, circuit, physics and storage benchmarks passed too. We confirmed 0 rebuilds of the static mesh cache over 300 frames, comparison against the reference mesh after 2,000 edits, comparison against the circuit reference implementation and a managed heap allocation of 0 bytes for 100,000 physics ticks. The scope and result are recorded in each `*-benchmark-results.json` and the Release log.

## Real-time 120 s continuous movement

The separate `--streaming-soak-test` accumulates real elapsed time at 20 TPS and ran for 120.0051891 seconds. **Expected 2,400 ticks = actual 2,400 ticks**, with 0 seconds discarded. It is a movement / generation / save check without rendering, and the OpenGL frame-time check is separated into the native modes above.

- 7,744 Updates: P50 0.0089 ms / P95 0.3273 ms / P99 0.5355 ms, max 19.7258 ms.
- At most 16 resident columns, 47 chunks and 2 load jobs; per frame integration / unload / capture at most 1 / 1 / 2.
- 53 markers created, 7 revisits during the run, and 3 markers confirmed restored after saving, discarding and reloading.
- 0 load jobs left after discarding and no save in progress.
- The final visited-column index has 477 entries and 1,211 stored chunk references. The forced-GC heap was 6,335,944 bytes after saving and 7,159,152 bytes after discarding all owners, and the total thread allocation was 900,051,896 bytes.

Resident chunks are bounded, but the visited-column / save-file index grows with the amount explored. Heap samples at 20-second intervals without forced GC were about 12.6 / 14.7 / 21.7 / 25.8 / 25.1 / 20.9 MB. This does not prove the process working set or the absence of leaks. Long-run, whole-system integrated performance will be measured additionally in Phase 12. [Raw results](streaming-soak-results.json), [run log](Release-streaming-soak-test.log)

## Known limits and unverified scope

- Real play coordinates are within X/Z ±1,000,000, natural terrain is Y0–63 and building is Y0–255. The range of internal integer coordinates differs from the real play range. Unloaded borders restrict movement and editing to prevent overwriting data or falling.
- The existing world area is preserved and the new generator is applied outside it. A cliff or a partly empty border can appear between the old area and the new terrain.
- Normal save file handling is asynchronous, but explicit saves, exports, first-save verification and the flush on exit can wait synchronously. The read limit of a stored column is 16 MiB, and the visited index, metadata limits, memory and disk capacity are real limits on the world size too.
- Because of the budget of 256 active falling blocks per tick, mass falling lengthens the update interval of individual blocks. The 512-block experiment above landed in 117 ticks. General entities, fall damage and item entities are Phase 09 scope.
- This local validation was done on Windows. Streaming checks were added to the Windows / Linux CI, but remote CI has not been run yet. Producing and running a shipped build and the systems of Phases 05–13 are not claimed as done.

## Reproduction

Run it from PowerShell at the repository root. The output directory is separated so it does not conflict with an existing Debug executable.

```powershell
./scripts/validate.ps1 -Configuration Debug -OutputDirectory artifacts/phase04-debug
./scripts/validate.ps1 -Configuration Release -OutputDirectory artifacts/phase04-release -Benchmarks -Graphics
Push-Location artifacts/phase04-release
dotnet ../build/Release/BlockCircuit.dll --streaming-soak-test | Tee-Object -FilePath Release-streaming-soak-test.log
Pop-Location
```

The 120 s check is not part of the default regression run or CI. The run log and JSON are kept in this directory.
