# Phase 00 baseline — 2026-11-04

Baseline source: 5e9823a9d45ff2ad93b86f8dd8e5b7d56f337433. Branch: feature/major-engine-expansion.
Environment: Windows x64 10.0.26200, .NET SDK 10.0.403, runtime .NET 10.0.14. Dates are shown in Asia/Seoul, and the JSON TimestampUtc keeps its original UTC. The old result files in the existing root were not overwritten.

## Build and regression checks

Both the Debug and Release builds had 0 warnings and 0 errors. In each configuration all 229 checks below passed (458 verdicts in total). The originals are in Debug-*.log / Release-*.log in this folder.

| Argument | Checks |
|---|---:|
| --self-test | 45 |
| --engine-tests | 41 |
| --gameplay-tests | 50 |
| --terrain-tests | terrain 50 + world session 5 |
| --controls-tests | controls 13 + sneaking 15 + camera 10 |
| Total per configuration | 229 |

Runs used the built .NET 10 DLL. The output path on this machine is bin/x64/<Configuration>/net10.0/BlockCircuit.dll. To reproduce, follow scripts/validate.ps1 in the repository. The game / baseline at the time was 60 TPS, and the switch to 20 TPS is the later Phase 01.

## CPU mesh measurement

[Original JSON](benchmark-results.json), [console log](benchmark.log). The same terrain: 10 chunks / 15,910 non-air cells. The median of 5 samples after a warm-up run of each method.

| Item | Per-face | Greedy |
|---|---:|---:|
| CPU mesh generation | 13.0986 ms | 5.8292 ms |
| Managed allocation | 4,402,008 B | 1,469,760 B |
| Rectangles | 7,768 | 2,432 |
| Vertices | 46,608 | 14,592 |

The rectangle count dropped by 68.69%. In the CPU cache check, a still scene of 300 frames did 0 mesh rebuilds, and an interior / border edit rebuilt 1 / 2 chunks. The whole still check took 0.7646 ms with 81,600 B allocated. 2,000 edits with seed 72031 matched a full fresh mesh exactly 20 times and caused 358 cache rebuilds. Including the comparison, it took 273.0816 ms with 153,006,344 B allocated.

## CPU circuit measurement

[Original JSON](circuit-benchmark-results.json), [console log](circuit-benchmark.log). 60 independent circuit networks, each with 1 lever / 4 wires / 1 lamp. The median of 5 samples of 200 toggles after a warm-up run.

| Item | Update of affected network | Full reference BFS |
|---|---:|---:|
| CPU time for 200 toggles | 0.9007 ms | 28.6499 ms |
| Managed allocation per sample | 351,240 B | 4,792,040 B |

The final Power matched the independent reference implementation. In 1,000 toggles only the relevant network was updated 1,000 times, and unrelated stone edits caused 0 updates. The incremental time includes the edit history. The definitions of the visited-cell counters differ, so the reduction in visited cells is not interpreted as a reduction in CPU time.

## Real OpenGL checks

On Windows Release, the 7 existing modes --smoke-test, --palette-smoke-test, --showcase-smoke-test, --terrain-smoke-test, --engine-smoke-test, --gameplay-smoke-test and --controls-smoke-test all had exit code 0. The logs, result JSON and PNG of each mode follow the originals in this folder.

The engine check confirmed 0 mesh rebuilds / GPU uploads in 118 still frames out of 125 frames, and resource release after shutdown. The gameplay check passed 9 verdicts over 90 frames / 75 ticks, and the controls graphics check passed 8 verdicts. The normal / palette / showcase / terrain modes are render-path runs and screenshot-generation checks and are not counted as separate numeric verdicts.

## Scope of the measurements

This is the baseline of the finite world of the time. CPU time and managed allocation are not frame FPS, P95 / P99, GPU memory or total resident memory. The stress allocation is not the size of surviving memory and includes the comparison of new meshes. Long play sessions, infinite streaming and the performance of future systems have not been measured. No speed-up rate is computed directly against older numbers from other runtimes / hardware. Re-running remote Windows / Linux CI and running a shipped build are outside this baseline.
