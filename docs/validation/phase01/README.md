# Phase 01 validation record — 2026-11-04

Target: Windows x64, SDK 10.0.403 / runtime .NET 10.0.14, Raylib-cs 6.1.0.
Preceding baseline commit: 445c17b. Commit message of this phase: refactor: finalize 20 tps simulation.

## Completed changes

The real game and the default GameClock were switched to 20 TPS / 50 ms. PhysicsProfile states gravity, jump, acceleration and friction explicitly, and PlayerBody applies horizontal momentum and post-move vertical damping. Per-frame input is passed through SimulationInput, and a short jump and a flight toggle are kept until the tick. The existing position interpolation and per-frame mouse look are kept. A 240 FPS setting / saving / settings UI was added. The save format stays at v1 / v2.

Main changed files:

- Core/Game.cs, GameClock.cs, GameSimulation.cs, SimulationInput.cs, GameplaySmoke.cs
- Core/GameSettings.cs, GameSettingsPanel.cs
- Physics/PlayerBody.cs, PhysicsProfile.cs
- Tests/PhysicsFoundationTests.cs, PhysicsBenchmark.cs, GameplayTests.cs, SneakTests.cs
- Program.cs, scripts/validate.ps1, .gitignore, README.md, ENGINE-NOTES.md, docs/physics.md, architecture.md, roadmap.md

On Windows the existing /core dump-ignore rule also excluded the new Core sources, so a directory exception was added. Verification output is separated in artifacts/build so it never conflicts with the lock of the running development EXE.

## Results

| Verification | Result |
|---|---|
| Debug / Release build | 0 warnings, 0 errors each |
| Existing headless checks | 229/229 passed each |
| New physics / input / FPS checks | 41/41 passed each |
| All headless checks | 270/270 passed each |
| Release graphics | smoke / palette / showcase / terrain / engine / gameplay / controls, all 7 with exit code 0 |
| Engine OpenGL check | 125 frames, 0 rebuilds / uploads in 118 still frames, all 21 allocations released, 0 VBOs after shutdown |
| Gameplay OpenGL check | 25 ticks in 90 frames at 60 FPS input time / 20 TPS, the existing 9 verdicts passed |
| Controls OpenGL check | the existing 8 verdicts passed |
| Settings screen visual check | 6 buttons including 240 FPS and their text are shown inside the panel |

The new checks verify exactly 600 ticks over 30 s at 30 / 60 / 144 / 240 FPS, accumulation over irregular frames, equivalence of the whole 80-tick trajectory, jump / flight input between ticks, a jump height of about 1.2522 blocks, steady speed and friction, walls / ceilings / cliffs / flight / teleport, and restoring the 240 FPS setting.

All the existing checks were kept. The cliff jump / walk checks were lengthened from 0.1 s to 0.25 / 0.2 s so they observe leaving the edge after acceleration, and the spatial, fall and support-surface verdicts were kept. The graphics event verdicts were moved to the real 20 Hz tick frame after the command.

## CPU and managed allocation

The physics benchmark measured 100,000 ticks after 10,000 warm-up ticks. The total was 121.4799 ms, managed allocation 0 B, and median / P95 / P99 were 1.1 / 1.7 / 1.9 µs. The original is [physics-benchmark-results.json](physics-benchmark-results.json). The measurement also includes the cost of instrumentation and collision-state checks.

The mesh / circuit benchmarks passed too: 0 mesh rebuilds in 300 still frames, 1 / 2 chunks refreshed for interior / border edits, a match in the 20 full comparisons after 2,000 edits, and the final circuit power matching the independent reference implementation. The original JSON and logs are kept in this folder. Because of runtime / hardware / JIT noise, no optimization claim of being faster than earlier samples is made.

Physics-call P95 / P99 are not rendering frame times. Long-run resident memory, the performance of new streaming / fluid / AI, remote Linux CI and running a shipped build were not measured in this phase. The reference sources and supported range of the profile follow [physics.md](../../physics.md).

## Reproduction and next step

    ./scripts/validate.ps1 -Configuration Debug -OutputDirectory artifacts/phase01-debug
    ./scripts/validate.ps1 -Configuration Release -OutputDirectory artifacts/phase01-release -Benchmarks -Graphics

The full output of each command is in Debug-*.log / Release-*.log. A user's world / settings are not saved by smoke runs. The next implementation is Phase 02 Registry / Event in the [roadmap](../../roadmap.md), and Phases 02–13 are not implemented.
