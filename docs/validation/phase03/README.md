# Phase 03 validation — .NET 10

Validated: 2026-11-04 (Asia/Seoul). Windows x64, SDK 10.0.403, runtime .NET 10.0.14, Raylib-cs 6.1.0. Following the user's instruction, no commit or push was made and work went only as far as git add.

## Completed scope

The world's real default save was split into a v4 manifest and 16³ chunk files. This integrates the Registry persistent-ID palette, negative coordinates, separating the content-dirty generation from the mesh revision, deleting empty chunks, migrating old v1 / v2 / v3, backing up originals, file checksums and recovery to the previous generation. CPU mesh generation / GPU updates use the chunk lifecycle states and tokens. Stale completions / save acknowledgements between state cancel / fail / retry and chunk regeneration are rejected.

The player's movement and generation area at that point was still the existing finite range. The save API handles cells over the whole int range, but streaming, background meshing and improving far-coordinate rendering precision are Phase 04 work.

Main changed files:

- World.cs: negative save coordinates, safe neighbor coordinates, metadata ownership and dirty integration
- World/Chunk.cs, ChunkCoord.cs, ChunkManager.cs, ChunkLifecycle.cs
- World/ChunkSaveStore.cs, RegistryPersistence.cs, WorldSession.cs
- Rendering/ChunkMesher.cs, BlockRenderer.cs, Circuits/CircuitSystem.cs
- Core/Game.cs, Core/EngineSmokeVerifier.cs
- Tests/ChunkLifecycleTests.cs, ChunkPersistenceTests.cs, StorageBenchmark.cs, TestSaveFiles.cs
- SelfTests.cs, Tests/EngineTests.cs, GameplayTests.cs, TerrainTests.cs
- Program.cs, scripts/validate.ps1, README.md, ENGINE-NOTES.md
- docs/storage.md, registries.md, architecture.md, roadmap.md

## Build and check results

| Verification | Result |
|---|---|
| Debug / Release build | 0 warnings, 0 errors each |
| Checks up to Phase 01 | 270 passed each |
| Registry / settings checks | 37 / 16 passed each |
| Chunk state / save checks | 30 / 44 passed each |
| All headless checks | 397 passed each |
| Release graphics | all 7 existing modes with exit code 0 |
| GPU engine | 125 frames, 0 rebuilds / uploads in 118 still frames, all 21 meshes released, 0 VBOs after shutdown |
| Gameplay / controls graphics | the existing 9 / 8 verdicts passed |

The checks cover floor division / restoring and CPU meshes at negative and integer-end coordinates, saving only dirty-owned chunks, reusing clean ones after loading, keeping deletions, lever / JSON / player / count / tick state, changing registration order and the data of vanished mods. Byte-level preservation of the backups of v1 / v2 / v3 originals was also confirmed.

The failure checks cover IOException injection after chunk writing and before the manifest commit, dirty retry, SHA-256 corruption and invalid references / paths, healthy .bak recovery, keeping the active world when both are corrupt, and generation preservation of a modify / delete during a save. They also confirm that a corrupt dirty chunk never overwrites the healthy backup, and that deleting and regenerating a chunk directly does not revive stale mod block data. An explicit replacement that keeps the same runtime fallback ID is also saved as dirty.

The existing save-rejection and regression checks were kept. The current-format number verdict was changed to v4, and the old v1 / v2 corruption verdicts keep running with an explicit SaveLegacy fixture. The chunk directory and .bak / .lock of temporary saves are also cleaned up when a check ends.

## Real performance and managed allocation

The median of 5 samples was measured on 32 sparse chunks. The whole path includes JSON, checksum verification, synchronous file Flush and cleanup.

| Operation | Median | Managed allocation | New chunk files / reused |
|---|---:|---:|---:|
| Full save | 45.7118 ms | 1,831,984 B | 32 / 0 |
| Save with no changes | 7.5991 ms | 719,912 B | 0 / 32 |
| Save after modifying one chunk | 9.5230 ms | 775,040 B | 1 / 31 |

A single load sample took 40.0601 ms with 2,676,080 B of managed allocation, and all stored cells matched. The original is in [storage-benchmark-results.json](storage-benchmark-results.json). These values are the synchronous CPU / I/O measurement of that machine and a small sparse layout, and are not FPS or large-scale streaming performance.

The existing mesh / circuit / physics benchmarks also passed. The mesh cache's match for still / border / 2,000 edits was kept, and the final circuit state matched the independent reference implementation. In 100,000 physics ticks managed allocation was 0 B. The original JSON and logs are kept in the same folder.

Because a full save can approach the 50 ms tick budget, this record does not claim there is no frame stall during saving. Work budgets, background processing and large-scale / long-run validation belong to the later Phases 04 / 12. Remote Linux CI and running a shipped build are not included in this local validation.

## Reproduction

    ./scripts/validate.ps1 -Configuration Debug -OutputDirectory artifacts/phase03-debug
    ./scripts/validate.ps1 -Configuration Release -OutputDirectory artifacts/phase03-release -Benchmarks -Graphics

The detailed file format, limits and restore procedure follow [storage.md](../../storage.md). Phase 03, the extent the user approved, is done, and the next phase is Phase 04 in the [roadmap](../../roadmap.md).
