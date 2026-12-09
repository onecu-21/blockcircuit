# First launch and world creation UX validation

Validated: 2026-11-05–06 (Asia/Seoul). Run in a real OpenGL window on Windows x64, .NET SDK 10.0.403, Raylib-cs 6.1.0. The [implementation and official research notes](../../startup-ux.md) and the [raw numbers](summary.json) are kept together.

## Build and regression checks

Debug and Release both built with 0 warnings and 0 errors. In each configuration the 707 below passed.

| Check | Count |
|---|---:|
| Base | 45 |
| Engine, chunk, Registry | 168 |
| Gameplay | 91 |
| Terrain, session | 55 |
| Controls, camera | 38 |
| Streaming, saving, falling | 128 |
| Inventory, crafting | 63 |
| Multiplayer | 63 |
| New world library and start flow | 56 |
| Total | 707 |

The start checks are 28 of WorldLibrary and 28 of StartupFlow and text editing. With real saves in temporary folders they confirmed independence per world, duplicate names and seeds, separating metadata from terrain, explicit backups, discovery of an existing world.json and recovery saves, quarantining damaged entries, keeping in Trash, and refusing deletion while the active save is locked. [Debug log](Debug/Debug-startup-tests.log), [Release log](Release/Release-startup-tests.log).

## Real game window and session

In both configurations all 11 graphics modes smoke, palette, showcase, terrain, engine, gameplay, controls, streaming, inventory, multiplayer and startup finished with exit code 0. Per-mode logs and JSON are kept in [Debug](Debug/) and [Release](Release/). After the full Debug checks, the connection-cancel / error-display fixes were applied and the affected multiplayer checks and the multiplayer / startup graphics modes were run again, and those results are in the logs. Release ran the full checks because of the feature change. After applying the final fix that prevents the opening click of the menu from being passed through, the startup / gameplay / multiplayer graphics checks of both configurations were re-run, and the startup check was re-run after the default font wording fix. Each folder holds the latest results and a final build.log with 0 warnings and errors.

The new --startup-smoke-test gives the normal Game constructor an isolated temporary app data path and runs the real screen renderer and session handlers. It does not automate physical mouse / keyboard input, and the interpretation of menu input was supplemented by code review and separate state checks. PNGs of the real window were opened to check the layout at 1280×800 and at the minimum size 960×640.

The 37 native checks include the following behaviors.

- Showing the title with no world file or terrain, the empty Singleplayer creation guidance, and returning to an empty list after cancelling creation.
- No work is issued before the loading screen has been drawn once. Entering only after the spawn column, floor, body and head space and render are ready, and blocking play input until the entering click is released.
- Applying name, seed and Natural / Classic, separate GUID saves, and restoring the blocks, inventory cursor and view of the selected world.
- Returning to the title after saving and releasing the streamer and GPU cache. Keeping the world when saving fails because of a real file lock, and a successful retry after the lock is released.
- Renaming never writes terrain files, cancelling a delete confirmation keeps the world, list search, and the cursor staying after closing title settings.
- Real loopback TCP join and leave from the title, no local placeholder save, showing an authentication failure, cancelling a pending connection with Back and going to the creation screen, reconnecting, and returning to the error panel when the host closes.

Debug had 16 loading frames out of 73 frames and Release 17 out of 74. Debug GPU mesh allocation 33 / release 33 and Release allocation 33 / release 33, with 0 GPU buffers after shutdown in both configurations. These are short flow and resource-lifetime checks and not an FPS benchmark or a WAN / long-run stability measurement. The user's real app data and saved worlds were not used as a test target.

[Debug native log](Debug/Debug-startup-smoke-test.log), [results](Debug/startup-smoke-results.json), [Release native log](Release/Release-startup-smoke-test.log), [results](Release/startup-smoke-results.json).

## Screens

![Title](startup-title-preview.png)

![Create: Game tab](startup-create-game-preview.png)

![Create: World tab](startup-create-world-preview.png)

![Saved world list and search](startup-small-world-list-preview.png)

![Game menu and returning to the title after saving](startup-pause-preview.png)

![Host connection closed notice](startup-connection-error-preview.png)

## Reproduction

Run it from PowerShell at the repository root.

~~~powershell
.\scripts\validate.ps1 -Configuration Debug -OutputDirectory artifacts/startup-validation/Debug -Graphics
.\scripts\validate.ps1 -Configuration Release -OutputDirectory artifacts/startup-validation/Release -Graphics
~~~

The quick check is --startup-tests and the real window check is --startup-smoke-test. Ubuntu / Windows headless start checks and an Ubuntu Xvfb start graphics check were also added to CI, and it is not claimed that remote CI was run or a shipped build verified by this local change. The UI is in English like the rest of the game, and Korean fonts and an IME UI were not included in this implementation.
