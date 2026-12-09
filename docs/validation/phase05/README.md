# Phase 05 inventory and crafting validation

Run on 2026-11-05 (Asia/Seoul), Windows 10.0.26200 / .NET SDK 10.0.403 / .NET runtime 10.0.14. The baseline commit is `365e03b0c95ee660c2ba86004edc3eb1c936c6c7` and the local working branch is `feature/inventory-crafting`. Following the user's instruction, changes went only as far as git add, with no commit or push.

## Implementation and scope of changes

- Of 36 slots, 9 are hotbar and 27 bag, with separate 2×2 / 3×3 crafting inputs, a cursor and a reserve for the old counts. It supports registered stack limits, move / merge / split / swap, even / one-at-a-time drags and Shift moves.
- Old counts are placed hotbar first and the rest stays in the reserve to prevent loss. Real placing consumes only the selected slot, and when the bag is full a mining that cannot be collected is refused. Undo of placing / mining also restores the slot layout.
- The crafting-table block (ID 180) was added after the existing IDs and the stick was registered. The existing numbers 0–179 are kept. 34 JSON recipes, shaped move / mirror and shapeless duplicate-ingredient comparison, and crafting that deducts atomically only when the result is taken are connected.
- E opens personal crafting, right-clicking a crafting table opens 3×3 crafting, and LIBRARY goes to the old search / category screen. Real screens were checked at 1280×800 and at the minimum 960×640.
- Q / Ctrl+Q dropping, a bounded still-pickup display and a path that collects when you come close after a 20-tick delay were added. GUID, count, position and delay are saved.
- An optional ItemInventory was added to v3 / v4 and cross-validated with the existing Counts. Slots, inputs, cursor, reserve, pickups and unregistered mod items are preserved. An old v2 with 180 counts is read as well.
- The first v4 slot migration backs up the original JSON and the referenced chunks separately. The backup can be restored even after the original chunk versions are later cleaned up, and the path of recovering a damaged current save from the .bak and then migrating / saving again was checked as well.

The main code is `Inventory/PlayerInventory.cs`, `Inventory/InventoryGesture.cs`, `Inventory/RecipeBook.cs`, `World/WorldInventory.cs`, `Core/InventoryPanel.cs`, `Core/InventorySmoke.cs` and `Assets/recipes.json`. The existing World, saving, edit history, game input / HUD, registries, packaging and validation / CI were also wired up. The detailed contract follows the [inventory document](../../inventory.md).

## Regression and save integrity

Debug and Release both built with **0 warnings and 0 errors**, each with **588 checks passed**. The existing 525 were kept and the following 63 were added.

| New check | Count | Main verification |
|---|---:|---|
| Inventory model | 16 | limits, full, split, drag, integer-max count migration, count preservation over 10,000 seeded operations |
| UI gesture controller | 7 | cursor kept after a click, left / right drag, Shift, cancel, rejecting a stale drag into a replaced world |
| Crafting | 14 | 2×2 / 3×3, shape / order, duplicate ingredients, extra input, invalid JSON definitions, atomicity when output space is lacking |
| Saving / world integration | 26 | 30 edit / save / reload cycles, undo, full bag, picking up only once, old / missing mods, failure injection, asynchronous copy, original backup / recovery |

Detailed results are kept in each configuration's `*-inventory-tests.log` and the other six regression logs. A missing-mod item was saved again without the mod and then re-registered to confirm count and slot. A bad slot save is rejected before changing the active world / belongings, and a failure injected just before the manifest commit preserves the previous save file.

## Native OpenGL

With the new inventory mode, **9 modes passed** (the existing 8 plus 1). The new mode rendered personal crafting, the crafting table, the library and the minimum window size for real over 100 frames, and confirmed 2 table crafts, dropping, and saving / reloading. The renderer was disposed before the window closed. Click / drag transitions were verified by headless checks of the gesture controller shared with the real UI.

The maximum frame of 163.3105 ms is an observation of the whole smoke run, including the synchronous mesh / GPU preparation of the first finite test world and the 60 FPS wait. Do not read it as the sustained FPS or a latency upper bound of normal play. The existing engine's 125-frame cache / GPU lifetime check and the streaming GPU check also passed. [Native results](inventory-smoke-results.json), [run log](Release-inventory-smoke-test.log)

![Personal crafting and slots](inventory-preview.png)

![Crafting table 3×3](crafting-preview.png)

![Minimum 960×640 window](inventory-small-preview.png)

## Measured CPU and allocation

Each scenario was measured on the owner thread after 50 warm-up runs. These are not GPU, file I/O or frame-time measurements.

| Scenario | Samples | P50 / P95 / P99 | Max | Total managed heap allocation |
|---|---:|---|---:|---:|
| Place then undo in real slots | 2,000 | 0.0125 / 0.0228 / 0.0288 ms | 0.5814 ms | 45,568,000 B |
| 3×3 compress → 2×2 decompress → redistribute input | 500 | 0.0814 / 0.0948 / 0.2085 ms | 0.3557 ms | 18,812,000 B |

After each scenario the original slot layout and the count of 9 ores were verified. The allocation includes transaction / crafting candidate snapshots. This is not a measurement that proves resident memory or the absence of long-run leaks. [Raw measurements](inventory-benchmark-results.json)

The existing mesh, circuit, physics, storage, streaming and falling benchmarks also passed. The original JSON / logs are kept in this folder. The 120 s streaming check keeps the Phase 04 record and was not re-run this time.

## Remaining scope

- A pickup is a still small cube. Throw / fall physics, entity collision, automatic despawning and a general entity engine remain for Phase 09.
- The default recipes use this game's current blocks. Smelting, durability, material tags / substitutes and recipe file watching were not implemented.
- The old v4 original backup restores the JSON together with its `.chunks` folder. Chunks that are missing because the original itself was corrupt are not newly created from the original backup; the healthy .bak is kept and used for recovery.
- A save that exceeds the current item registration limit or is invalid is rejected rather than truncated automatically. The legacy Inventory array is not modified directly in slot mode.
- These are local Windows results. Checks for both OS in CI and a Linux native command were added, but remote CI was not run. The recipes were really copied into the build output and used in the checks. Publish runs and ZIP distribution verification were left to Phase 13, and because the Python run alias in this environment does not provide a usable runtime, running package.py was not verified.

## Reproduction

```powershell
./scripts/validate.ps1 -Configuration Debug -OutputDirectory artifacts/phase05-debug
./scripts/validate.ps1 -Configuration Release -OutputDirectory artifacts/phase05-release -Benchmarks -Graphics
```

The individual modes are `--inventory-tests`, `--inventory-benchmark` and `--inventory-smoke-test`. Temporary test worlds are used instead of real user saves. The next phase is Phase 06, lighting and day / night.
