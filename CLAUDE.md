# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Block Circuit is a voxel sandbox (mining, building, lever/wire/lamp circuits, crafting, direct-IP multiplayer) in C# / .NET 10 rendering with Vulkan 1.1 through Silk.NET (`Graphics/`). It is a single project with no solution file, test framework or linter. README, `docs/` and in-game UI text are in English; the Korean documentation lives in the GitHub Wiki (https://github.com/onecu-21/blockcircuit/wiki, source in a separate wiki repository).

## Commands

```powershell
dotnet build -c Release
dotnet run -c Release                          # play
dotnet run -c Release -- --engine-tests        # one headless suite
./scripts/validate.ps1                         # build + all headless suites
./scripts/validate.ps1 -Configuration Debug    # same, Debug
./scripts/validate.ps1 -Graphics -Benchmarks   # also native smoke tests and benchmarks
```

### Tests

Tests are command-line modes of the game executable, dispatched in `Program.cs`. Each class in `Tests/` (and `SelfTests.cs`) has a static `Run()` with a local `Check(bool, name)` that throws on the first failure.

- Headless suites: `--self-test`, `--engine-tests`, `--gameplay-tests`, `--terrain-tests`, `--controls-tests`, `--streaming-tests`, `--inventory-tests`, `--multiplayer-tests`, `--startup-tests`, `--mod-tests <dir with the example mod DLL>`.
- Narrower subsets: `--chunk-tests`, `--registry-tests`, `--falling-tests`.
- There is no per-test filter. To run a single test class, use a flag that maps to it or temporarily add one in `Program.cs`.
- `--*-smoke-test` modes need a display and a Vulkan 1.1 driver (CI uses Xvfb, Mesa lavapipe and the validation layer via `BLOCKCIRCUIT_VK_VALIDATION=1`). They do not load or overwrite user saves.
- A misspelled flag is not rejected: it launches the normal game (or smoke mode if it ends in `smoke-test`).
- Benchmarks and smoke tests write JSON/PNG into the current directory, and some of those files are tracked at the repo root. `validate.ps1` runs them from `artifacts/validation/` to avoid overwriting them.
- A new suite must be added to `Program.cs`, `scripts/validate.ps1`, and both jobs (Linux and Windows) in `.github/workflows/build.yml`.
- Chat and slash commands live in `Commands/CommandProcessor.cs` (parsing and permissions, headless-tested by `CommandTests` inside `--multiplayer-tests`), `Multiplayer/OperatorCommands.cs` (host and console authority) and `Core/GameChat.cs` (the box); the protocol version in `NetworkProtocol.Version` must change whenever a message type is added.
- The Windows client ships as an MSI built from `Installer/BlockCircuit.wxs`; installed CI builds (assembly version `0.1.<run number>` (shown as `v0.1.<run number>`)) check GitHub Releases for a newer MSI through `Core/Updater.cs`.

## Architecture

### Layering

- `Game` (global namespace) is one large `partial class` spread over `Core/*.cs` and `BlockPalette.cs`. It owns the window, frame loop, UI, input, and the lifetime of world, renderer, streamer and network sessions. Some native smoke tests are partials of it too.
- `World` (namespace `BlockCircuit`) is a `partial class` split between `World.cs` and `World/*.cs` (streaming, persistence, inventory, networking, falling blocks).
- Simulation code (`World/`, `Physics/`, `Circuits/`, `Inventory/`, `Content/`, CPU meshing in `Rendering/ChunkMesher.cs`) runs without a window, which is what makes the headless suites possible. Keep window, input and GPU calls out of it.

### Graphics

`Graphics/` is the only code that talks to Vulkan and GLFW: `Gfx` (window, input, 2D and 3D shapes, textures, screenshots), `Imm` (immediate quads and a matrix stack) and `Gpu` (device, one frame in flight, offscreen 4x MSAA target blitted to the window). GLSL in `Shaders.cs` is compiled at startup. `ChunkMesh.Update` must run between `BeginDrawing` and that mesh's first draw. Screenshots read the last finished frame, so take them after `EndDrawing`.

### Tick and threading

- Simulation is fixed at 20 TPS (`GameClock`), independent of render FPS. Input is sampled per frame, buffered (`SimulationInput`, action queue) and consumed in ticks; positions are interpolated for rendering.
- The world has a single owner thread. Background tasks (terrain load/generation, CPU meshing, saving, network I/O) work only on snapshots or detached copies and never touch live world collections. GPU work stays on the render thread.
- Async results are accepted only if still current: save receipts are checked against chunk content revision, mesh results against mesh revision and lifecycle token.
- Per-frame streaming budgets are listed in `docs/streaming.md`.

### Chunks, streaming and saves

- Chunks are 16³; coordinates use floor division for negatives. Terrain generates at Y 0–63, building goes to Y 255. `GenerationVersion` picks the streaming generator per world: new worlds use v3, older saves stay on v2 (its output is hash-pinned). `World.Size`/`World.Height` (40×28×40) describe the legacy finite area and snapshot format, not the playable bounds.
- `Chunk.Revision` (mesh invalidation) and `Chunk.ContentRevision`/`IsDirty` (needs saving) are deliberately separate.
- Unloaded columns are collision boundaries, not empty air.
- Save format v4 is a manifest (`world.json`) plus immutable, SHA-256-checked chunk files in `world.json.chunks/`, with `.bak` recovery. v1–v3 must remain loadable, and the original is backed up on migration.
- User data lives in `%LOCALAPPDATA%\BlockCircuit` (`worlds/<GUID>/`, `settings.json`, `game.log`).

### Content IDs

- Persisted identity is the string `ContentId` (`namespace:path`). Runtime numeric IDs depend on registration order and must not be saved.
- The built-in `Block` enum values and the explicit name table in `Content/LegacyBlockIds.cs` are save-compatibility contracts.
- `GameRegistries` are frozen before a `World` uses them. Look up block metadata through `world.Registries.Blocks`; `BlockCatalog` covers built-ins only.
- Unknown content renders as Stone but its original ID, data and counts must survive a save round trip.

### Multiplayer

The host owns simulation and saves; clients hold a replica. Clients send intents (place, mine, slot operations), not state, and the host validates them. Undo/redo is single-player only. A client replica is never written to a personal save.

### Mods

`Modding/Api.cs` is the public, Fabric-named mod API (see `docs/modding.md`); `examples/ruby-mod` is a separate project excluded from the game build and compiled by `validate.ps1` and CI. Mods are loaded only for real play, not for tests or smoke runs.

## Documentation

Current contracts are in `docs/{physics,registries,storage,streaming,falling-blocks,inventory,multiplayer,startup-ux,modding}.md`. `docs/architecture.md` (apart from its opening section), `ENGINE-NOTES.md`, `docs/baseline/` and `docs/validation/` include historical records (for example 60 TPS or a finite world), so check them against the code before relying on them.

## Workflow

- Develop on `Developing`. A push to `main` publishes a GitHub Release automatically after the Linux and Windows jobs pass (`docs/releases.md`); the release tag is `main-<run>-<attempt>`.
- Release packaging happens in `.github/workflows/build.yml` (single-file publish, MSI, server executables). `scripts/package-release.ps1` and `package.py` are older local helpers.
- `docs/roadmap.md` rules: phases are done in order (next is Phase 06, lighting and day/night); the user does commits and pushes, so stop at `git add`; do not delete or disable checks to make them pass; do not report unrun verification or unimplemented features as complete.
