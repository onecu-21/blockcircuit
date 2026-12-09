# Block Circuit — a .NET voxel sandbox

English · [한국어](README.ko-KR.md)

> More documentation in Korean is on the [GitHub Wiki](https://github.com/onecu-21/blockcircuit/wiki).

Block Circuit is a 3D voxel game written in C# / .NET 10 and rendered with Vulkan. It has single-player, direct-IP multiplayer, mining, block building and lever / wire / lamp circuits. It is an independent prototype inspired by Minecraft and uses none of its code or assets.

It ships **179 placeable blocks plus stick items**, a 36-slot inventory (9-slot hotbar included) and 2×2 / 3×3 crafting. The searchable block library and the procedural pixel textures are still there. A new world starts with 128 of each block; whatever does not fit in the hotbar can be taken from the inventory.

World data is split into 16×16×16 chunks. Only changed chunks are re-meshed (greedy meshing, GPU mesh cache). Chunks around the player are generated and loaded in the background, and distant chunks are saved and released from memory and GPU. You can walk into negative coordinates, past the legacy 40×28×40 area. New terrain is generated at height 0–63; building and flying go up to 255. Play coordinates are limited to X/Z ±1,000,000 because of float precision, while saved coordinates keep the full integer range. See [ENGINE-NOTES.md](ENGINE-NOTES.md) for the structure, how it was verified and what is planned.

Other features: a **fixed 20 TPS simulation, circuit updates limited to changed networks, undo / redo, flight with collision, and a settings screen**. Hotbar layout and display / mouse settings persist across runs.

## Downloads

Every push to `main` that passes the Linux and Windows checks publishes a GitHub Release (`main-N`). See [Releases](https://github.com/onecu-21/blockcircuit/releases/latest).

| Asset | Use |
|---|---|
| `BlockCircuit-client-win-x64.msi` | Windows installer for the game. Installs to `Program Files\BlockCircuit` with a Start menu shortcut. |
| `BlockCircuit-client-linux-x64-jit.zip` | Linux client with its native libraries. |
| `BlockCircuit-server-win-x64-jit.exe`, `BlockCircuit-server-linux-x64-jit` | Windowless dedicated server. |
| `*.sha256` | SHA-256 checksums. |

No separate .NET install is needed. The client needs Windows or Linux x64 and a Vulkan 1.1 capable GPU or driver. Details are in [docs/RELEASE-RUNNING.md](docs/RELEASE-RUNNING.md).

**Updates.** An installed Windows build checks the latest release when it starts. If there is a newer build, the title screen shows **Update to v0.1.N**; clicking it downloads the MSI, verifies its SHA-256 and starts the installer. Local builds never update themselves.

Source: use **Code → Download ZIP** or clone the repository. `bin/`, `obj/` and `dist/` are created by builds. Development happens on `Developing`; a push to `main` releases. See [docs/releases.md](docs/releases.md).

## First run

From the title screen choose **Singleplayer → pick a world / Create New World → Game and World settings → enter**. **Esc → Save and Quit to Title** saves and returns. Existing saves appear in the list, and creating a new world never touches older ones. See the [start-up UX notes](docs/startup-ux.md) and the [validation record](docs/validation/startup-ux/README.md).

## Graphics and natural terrain

![The new lighting and the natural terrain for seed 2026 in the real game](terrain-preview.png)

Warm lighting follows the sun, with ambient light, a sky and sun that follow the camera angle, and distance fog. Excess pixel noise and grid seams on grass, dirt, stone and leaves were reduced. Press **F1** to hide the HUD for screenshots.

A new world is created from the creation screen with a name, seed and terrain type. Natural terrain (version 3) has wide plains and forests, rare large mountains, lakes and deserts, with caves and small ore veins underground. Water does not flow; press Space to swim up. Implementation and references are in [GRAPHICS-TERRAIN.md](GRAPHICS-TERRAIN.md).

Saved worlds load with their original block state. Streamed terrain is generated outside the old area, and sand, red sand and gravel obey gravity. Each world has its own save folder.

More on the engine: [architecture](docs/architecture.md), [roadmap](docs/roadmap.md) with the status and verification conditions of each phase, and the [.NET 10 baseline](docs/baseline/2026-11-04/README.md).

## Direct-IP multiplayer

In **Multiplayer** on the title screen enter the host IP, port and password and press **JOIN BY IP**; no personal world is opened. To host, open the world to share in Singleplayer, then choose **F8 → HOST WORLD**. The default port is TCP **25565**, with **one host plus up to eight guests**. Use 127.0.0.1 on the same PC and the host's LAN IP on the same network.

Building, mining, circuits and player positions are shared; inventory and crafting materials stay per player, and a returning player gets their items back from the same local profile. When joining from a personal world, save it first and return with **F8 → LEAVE / CLOSE SESSION**. If you joined from the title screen you return to the title screen, and Esc → **Disconnect** also returns to the title. The host saves the shared world. For internet play you must make the TCP port reachable from the internet yourself.

A windowless **dedicated server** is available as a separate download. Run it with `--bind 0.0.0.0 --port 25565 --world data/world.json`, and set the password in the `BLOCKCIRCUIT_SERVER_PASSWORD` environment variable. `--help` lists all options. Type commands such as `list`, `say hello`, `tp Amy 10 64 10`, `give Amy stone 64`, `kick Amy` and `stop` into its console; players press T in the game to chat and use `/help` (see `docs/multiplayer.md`).

See [multiplayer](docs/multiplayer.md) and the [real TCP and graphics validation](docs/validation/multiplayer/README.md).

## Controls

Supported actions follow the PC defaults of the [official Minecraft controls](https://www.minecraft.net/article/minecraft-controls). The old 8-slot hotbar layout is kept and glass is added in slot 9. Screenshots go to `screenshots/` in the data folder.

Extra shortcuts of this game: circuit debugger (F4), new world (F6), settings (F10), save / load (Ctrl+S / O), undo / redo (Ctrl+Z / Y). Offhand swap (F) and chat (T) are not supported and have no assignment.

| Input | Action |
|---|---|
| WASD / mouse | Move / look |
| Space | Jump; hold to keep jumping after landing |
| Space in water | Swim up; climb out onto a bank |
| Left Ctrl / W twice | Sprint |
| Left Shift | Sneak; stops you walking off cliffs on the ground |
| Hold left mouse | Mine; time depends on the material |
| Right mouse | Toggle a lever / place a block (hold to keep placing); with Shift, place instead of toggling |
| 1–9 / mouse wheel | Select hotbar slot |
| Middle mouse button | Assign the block you look at to the current hotbar slot |
| E | Open / close the slot inventory and 2×2 crafting; **LIBRARY** switches to the search screen |
| Right-click a crafting table | Open 3×3 crafting |
| Q / Ctrl+Q | Drop one item / the whole selected stack |
| Ctrl+Z / Ctrl+Y | Undo / redo the last edit |
| Space twice | Toggle flight (blocks still collide) |
| Space / Left Shift while flying | Ascend / descend; flight ends at the floor. Momentum is kept when flight is turned off |
| H | Show / hide the controls help |
| F1 | Show / hide the HUD |
| F6 | Save the current world, return to the title and open the new-world screen |
| F8 | Host, join or leave IP multiplayer |
| F3 | Show / hide engine debug info |
| F4 | Show / hide circuit debug info and signal strength |
| F2 | Take a screenshot |
| F5 | First person → third person from behind → third person from the front |
| Ctrl+S / Ctrl+O | Save / load the world |
| F10 | Open / close settings |
| Esc | Close the open screen or open the game menu; you can save and return to the title |
| Close the window | Auto-save and quit |

Movement and mining pause while the inventory or crafting window is open. Left-click moves, merges and swaps; right-click splits or places one; drag distributes; Shift-click moves quickly. Clicking the result crafts by consuming the materials, and Shift-clicking the result repeats as far as space allows. Crafting materials and the cursor item are saved too. See [inventory and crafting](docs/inventory.md) for details and the 34 JSON recipes.

Open the old block library with **LIBRARY**. Click a slot below, or press **1–9** while not typing in the search box, to choose the slot to replace, then click the block you want. Close with **E (when not searching) / Esc / CLOSE** and place the block you chose. Assigning a slot does not add to the count: placing consumes one and mining returns it.

Pick a material with the category buttons on the left and click the search box to search by **English block name**, for example `diamond`, `cherry` or `blue`. Search stays inside the current category, so choose `All blocks` to search everything. Change pages with the mouse wheel, `PREV` / `NEXT`, or **PageUp / PageDown** while not typing in the search box.

In single-player, undo remembers up to **128 successful mining, placing and lever actions**. Multiplayer does not support undo / redo, to avoid conflicts in shared counts and edits. Wires and levers recovered when their support is mined, and the inventory counts, are restored by the same action. A new edit clears the redo history, and loading a world clears both. Restoring a block inside the player's body is rejected. The history is lost on exit. When the simulation changes the world itself (falling blocks, chunk unloading and so on), the edit history is cleared to avoid conflicting count restores.

More documents: [physics](docs/physics.md) (20 TPS movement, jumping, input buffering, validation), [streaming](docs/streaming.md) (work budgets, saving, coordinate limits), [falling blocks](docs/falling-blocks.md) (targets, landing and saving rules), [registries](docs/registries.md) (registration, events, keeping mod IDs) and [storage](docs/storage.md) (chunk state, atomic saves, recovery).

## Display and control settings

**F10** changes the target FPS (30 / 60 / 120 / 144 / 240 / unlimited), field of view (60–100°), mouse sensitivity and draw distance (32–128 blocks). Defaults are 60 FPS, 72° FOV, 1.00× sensitivity and 64 blocks; sensitivity ranges from 0.40× to 2.40×. Movement, mining, placing and circuit changes always run at 20 ticks per second regardless of FPS.

Changes apply immediately. **SAVE** stores the settings and the 9 hotbar slots with the selected slot in `settings.json` in the app data folder; Ctrl+S or a normal world exit saves them too. **RESET DEFAULTS** restores the settings and hotbar. Without a settings file the game starts with defaults, and if the file is unreadable or malformed it starts with defaults and shows a notice.

## Character skins

Drag a Minecraft Java-style 64×64 PNG (the old 64×32 format works too, at most 48 KB) onto the game window. Outer layers and 3-pixel-arm (slim) skins are supported; slim is detected by whether the fourth column of the right arm is transparent. The file is copied to `skin.png` in the app data folder and removed with **REMOVE SKIN** in settings. It is visible in third person (F5), on your first-person arm and to other multiplayer players. A skin changed during a session reaches others after you reconnect.

## Mods

There is a C# mod API structured like Fabric (Java Fabric mods cannot run). Put the DLL in `mods` in the app data folder. See [docs/modding.md](docs/modding.md).

## Block library

**179** blocks are available, excluding air and the unplaceable bedrock.

| Category | Count | Representative blocks |
|---|---:|---|
| Natural | 14 | grass, dirt, sand, red sand, gravel, clay, snow, ice, mud, moss, mycelium |
| Wood | 25 | logs, planks, leaves and the crafting table for oak, birch, spruce, jungle, acacia, dark oak, mangrove and cherry |
| Stone | 39 | stone, cobblestone, stone bricks, granite, diorite, andesite, deepslate, blackstone, sandstone, obsidian, quartz, prismarine |
| Ores | 22 | coal, iron, copper, gold, redstone, lapis, diamond, emerald and quartz ores, mineral blocks, copper by oxidation stage |
| Glass | 17 | clear glass and 16 colors |
| Wool | 16 | 16 colors |
| Concrete | 16 | 16 colors |
| Terracotta | 16 | 16 colors |
| Decor | 11 | pumpkin, melon, hay bale, sponge, glowstone, sea lantern, honeycomb, honey, slime, magma, amethyst |
| Circuit | 3 | Signal Wire, Lever, Circuit Lamp |

Wood grain, brick joints, ore and cloth are told apart by textures the game generates. Ordinary materials and decor are cube building blocks. **Sand, red sand and gravel fall and land when unsupported**, and the position, velocity and block data of falling blocks are saved. Ice sliding, slime bounce, honey stickiness, magma damage, sponge water absorption and copper oxidation over time are not implemented. Glowstone and sea lanterns look bright but give no dynamic light. Redstone ore is only a mining block; circuit signals use the parts in the `Circuit` category.

## Game modes

Chosen on the Game tab when creating a world; it cannot be changed afterwards.

| Mode | Blocks | Flight | Health |
|---|---|---|---|
| Creative | Unlimited, instant mining | Yes | None |
| Survival | Start empty-handed and collect by mining | No | Fall and drowning damage, slow regeneration |
| Adventure | Cannot break or place; levers and crafting tables work | No | Same as Survival |

When you die you restart at the spawn point and keep your items. There is no hunger and there are no mobs. Worlds created before game modes existed show as Sandbox, with finite block counts and flight as before. Multiplayer follows the host world's mode, and a guest's health refills on each join.

## Worlds and saves

The first launch shows the **Singleplayer / Multiplayer / Options / Quit Game** title. In Singleplayer pick a saved world or press **Create New World**. If no world is saved the creation screen opens first, and Cancel returns to an empty list. Terrain is not generated and no save file is written while you are on the title screen or the list.

On the **Game** tab of the creation screen set the name, and on the **World** tab the seed and the **Natural / Classic** terrain. The seed is an integer from -2147483648 to 2147483647 and is random when left empty. Classic starts from the old starting terrain with new terrain continuing outside it. **Ctrl+Tab / Ctrl+1 / Ctrl+2** switch tabs.

The world list supports search by name, selection and entering with a double-click. **Edit → Save Name / Make Backup** renames and backs up; **Delete** asks for confirmation and moves only that world to `trash/`. In game, **Esc → Save and Quit to Title** saves and returns. If saving fails an error is shown and the current world stays. The researched official flow and per-screen behavior are in [start-up UX](docs/startup-ux.md).

Chunked terrain and underground passages continue as the player moves. Terrain that is not loaded yet is treated as a collision boundary and you can move on when it is ready. A new world gets seed-based mountains, plains, caves, ores and trees. The player has gravity and block collision, and the bottom bedrock cannot be mined.

Ctrl+O during play returns to the last saved state of the world, and closing the window saves the current state automatically.

The app data folder is `%LOCALAPPDATA%\BlockCircuit` on Windows and `~/.local/share/BlockCircuit` on Linux (.NET's `LocalApplicationData`). New worlds are saved in `worlds/<GUID>/world.json` and `world-info.json` below it, so worlds with the same name get different folders. `settings.json`, `multiplayer-profile.json`, `backups/` and `trash/` are in the app data folder.

`game.log` in the app data root records save results and settings / load errors; check it when an error is shown.

**Saves from older versions still load.** A `world.json` or recovery `world.json.bak` in the app data folder is discovered as an existing world; opening the list does not move or rewrite the original. Terrain, block counts, circuits and player position are kept. When a v1 save is migrated, starting counts are filled in for blocks that did not exist then. The old area is not regenerated, and ores and trees are placed in newly generated areas outside it. The hotbar layout stays in the separate `settings.json`.

The current save format is **v4**: `world.json` holds the world metadata and chunk references, and `world.json.chunks/` holds a string-ID palette and state per 16³ chunk. Only changed chunks are written as new files, and the previous files are kept until the save completes. v1 / v2 / v3 files are still read, and the original is preserved in `backups/` on the first v4 save. A damaged current save can be recovered from the verified `world.json.bak`. When moving a normal v4 save or a Trash item, keep the JSON, `.chunks/` and `.bak` together. The v3 backup made by **Make Backup** is standalone: after quitting the game, copy it to `world.json` in the world folder to restore it. See [storage](docs/storage.md) for the format and its limits.

## Building a circuit

1. Place a `Lever` on flat ground (default hotbar slot 7).
2. Place `Signal Wire` next to the lever (slot 6).
3. Place a `Circuit Lamp` at the end of the wire (slot 8).
4. Look at the lever and press the **right mouse button**; the wire and lamp light up.

There is an example circuit in front of the start position. A lever emits signal 15 and the signal drops by 1 per wire or lamp. Signals only pass to the six face-adjacent neighbors; there is no diagonal connection and no conduction through ordinary blocks. A lamp receives a signal but does not pass it on. Wires and levers need a solid block directly below, and are recovered when that support is mined. Cutting the wire turns off the disconnected part immediately.

Circuits are limited to the basic lever, wire and lamp. Pistons, repeaters, comparators and mobs are not included.

## Running from source and validating

Install the .NET 10 SDK and run in this folder:

```bash
dotnet run -c Release
```

Linux needs a desktop display, a Vulkan driver and the X11 libraries. Windows and Linux x64 are targeted; macOS is not verified.

```bash
dotnet build -c Release
dotnet run -c Release -- --self-test
dotnet run -c Release -- --engine-tests
dotnet run -c Release -- --gameplay-tests
dotnet run -c Release -- --terrain-tests
dotnet run -c Release -- --controls-tests
dotnet run -c Release -- --streaming-tests
dotnet run -c Release -- --inventory-tests
dotnet run -c Release -- --multiplayer-tests
dotnet run -c Release -- --startup-tests
dotnet run -c Release -- --startup-smoke-test
dotnet run -c Release -- --benchmark
dotnet run -c Release -- --circuit-benchmark
dotnet run -c Release -- --physics-benchmark
dotnet run -c Release -- --storage-benchmark
dotnet run -c Release -- --streaming-benchmark
dotnet run -c Release -- --falling-benchmark
dotnet run -c Release -- --inventory-benchmark
dotnet run -c Release -- --multiplayer-benchmark
dotnet run -c Release -- --multiplayer-session-benchmark
dotnet run -c Release -- --streaming-soak-test
```

`./scripts/validate.ps1` builds and runs all headless suites; add `-Graphics -Benchmarks` for native smoke tests and benchmarks. CI runs the headless suites, the example mod, the native Vulkan smoke tests (software Vulkan with the validation layer) and the published executables on Linux and Windows. Logs and screenshots from earlier verification runs are kept in [start-up UX](docs/validation/startup-ux/README.md), [Phase 05](docs/validation/phase05/README.md) and [multiplayer](docs/validation/multiplayer/README.md); those records describe the state at the time they were made.

`--benchmark` writes the CPU meshing and edit load to `benchmark-results.json`, and `--circuit-benchmark` writes the circuit computation load to `circuit-benchmark-results.json`. CPU benchmarks are kept separate from real GPU FPS measurements. Results and what they cover are in the [engine notes](ENGINE-NOTES.md).

On a machine with a display, each command below renders 30 frames, saves a preview PNG and exits. Smoke tests never load or overwrite existing saves.

```bash
dotnet run -c Release -- --smoke-test
dotnet run -c Release -- --palette-smoke-test
dotnet run -c Release -- --showcase-smoke-test
dotnet run -c Release -- --terrain-smoke-test
```

| Command | Output | Content |
|---|---|---|
| `--smoke-test` | `smoke-test.png` | default world and game screen |
| `--palette-smoke-test` | `palette-preview.png` | block library |
| `--showcase-smoke-test` | `blocks-preview.png` | exhibition of all blocks |

To check GPU cache updates and lifetime on a real Vulkan device:

```bash
dotnet run -c Release -- --engine-smoke-test
dotnet run -c Release -- --gameplay-smoke-test
dotnet run -c Release -- --controls-smoke-test
dotnet run -c Release -- --streaming-smoke-test
dotnet run -c Release -- --inventory-smoke-test
dotnet run -c Release -- --multiplayer-smoke-test
```

`--engine-smoke-test` checks that a still scene does no mesh rebuilding or GPU upload, that the needed chunks are updated on block edits and at chunk borders, that lamp power updates the appearance, and that GPU resources are released when chunks are removed and the world is reloaded; it writes `engine-smoke-results.json`. `--gameplay-smoke-test` verifies the new gameplay features and writes `gameplay-smoke-results.json` and `gameplay-preview.png`. See the [engine notes](ENGINE-NOTES.md) for the coverage and measurements.

## Release builds

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -o dist/publish
```

The Windows installer is built from `Installer/BlockCircuit.wxs` with WiX (`wix build Installer/BlockCircuit.wxs -d Version=0.1.N -d SourceDir=dist/publish -arch x64 -o BlockCircuit-client-win-x64.msi`). CI does all of this on every push to `main`: publish, test the published executable without an `Assets` folder, build the MSI, and attach everything to the release. `package.py` and `scripts/package-release.ps1` are older local packaging helpers that make source and Windows ZIPs.

## Licenses

Licenses of third-party components are in `licenses/`. The UI font IBM Plex Sans is under the SIL Open Font License 1.1; its full text is in `Assets/fonts/OFL.txt`. Dependencies are listed in the project files.
