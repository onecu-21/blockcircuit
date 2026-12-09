# First launch and world selection UX

## Researched flow and the criteria applied

The official Minecraft introduction explains entering from the main menu through **Singleplayer → Create New World**. That is the basis for replacing the old BlockCircuit start, which spawned straight into a world, with a title where the player chooses an intent. [Official Minecraft getting-started guide](https://www.minecraft.net/en-us/article/how-minecraft)

The official Java 1.19.4 release notes describe a world-creation screen split into Game, World and More tabs, with Ctrl+Tab and Ctrl+number to move between them. Following that structure, BlockCircuit puts the name and the Sandbox description on **Game** and the seed and Natural / Classic terrain on **World**. These are two tabs matched to the settings we support, not a copy of the whole current Minecraft screen. [Official Minecraft Java 1.19.4 release notes](https://www.minecraft.net/en-us/article/minecraft-java-edition-1-19-4)

The scope here is the flow from the first launch, choosing a world and coming back to the main menu. BlockCircuit's blocks, controls and save format are kept.

## User flow

- On first launch a title appears with a usable cursor. Choose among Singleplayer, Multiplayer, Options and Quit.
- Singleplayer shows a world list that can be searched by name and scrolled. You check the world name, terrain, last played time and seed, and enter with Play Selected World, Enter or a double-click. In Edit you rename and back up, and Delete goes through a separate confirmation screen.
- In the Game tab of a new world, set a name of up to 64 characters. In the World tab leave the seed empty for a random one or enter an integer from -2147483648 to 2147483647, and choose Natural / Classic. Classic is the old starting area with new terrain continuing outside it. Ctrl+Tab, Ctrl+1 and Ctrl+2 switch tabs. Existing worlds are not changed before creating, and the same name becomes a separate world.
- While a world is being created or opened, a loading state is shown and play input is not accepted. Only after success does it switch to the game screen and mouse look. On failure it returns to the previous selection / creation screen with an error.
- The in-game Esc menu offers continue, settings, multiplayer management and save-and-return-to-title. If saving fails, the world being played is not discarded.
- Choosing Multiplayer on the title starts an IP join without opening a personal world first. Hosting is managed after opening the world to play. The session / inventory preservation rules of multiplayer follow the [multiplayer document](multiplayer.md).
- Options on the title lets you change settings without creating or loading a world.

Going straight to the creation screen from an empty list is BlockCircuit's own choice. Cancelling returns to the empty world list, where you can create again or go back to the title with Back. We do not assume that every Minecraft version skips the empty list. On the title you choose items with Tab / Up / Down arrows and run them with Enter / Space. Text fields support Ctrl+A/C/V, left / right / Home / End, Backspace / Delete.

## World list and saving

The app data root is .NET `LocalApplicationData/BlockCircuit`, normally `%LOCALAPPDATA%\BlockCircuit` on Windows. A new world has `worlds/<GUID>/world.json` and `world-info.json` below the root. The name is for display and is never used as a path. Each world keeps its own blocks, slots, cursor, crafting and guest records. Display / control settings and the multiplayer connection profile are kept separately in the root's `settings.json` and `multiplayer-profile.json`.

Merely entering the list never generates terrain or rewrites an existing save. If you explicitly choose Make Backup in Edit, a standalone restorable v3 backup is made in the root `backups/` without changing the original world or its last-played time. The description in the list, such as name and creation / last-played time, is separated from the real world file. One world with a damaged description does not hide other healthy worlds, and any possible recovery is done when that world is explicitly opened.

A `world.json` or recovery `world.json.bak` in an old save folder is discovered as an existing-world entry in the list. The original JSON and chunks are not moved or replaced with new terrain just because the start screen was opened. A new world is made in a separate folder.

Removing a world moves only that world's files into `trash/` after user confirmation. This does not remove other worlds, app settings or connection profiles. Before restoring from Trash, quit the game and restore the stored JSON together with `.chunks/` and `.bak`. Older global backups remain separately from deleting that world.

Create New World from F6 or Esc goes to a separate creation screen after the current world is saved successfully. You never need to rename or delete an existing save to make a new world. An explicit backup is made from Edit in the list. Creating another world is blocked during active multiplayer.

## Verification scope

`WorldLibraryTests` of `--startup-tests` check, on real temporary folders: empty start, creating / modifying / re-entering different worlds, name / seed, last played, path safety, damaged entries, discovery of existing files, recovery saves, backup, reversible removal and preservation on creation failure. `StartupFlowTests` check the state transitions among title, list, creation, loading and return, loading failure, releasing the input used to enter, and text editing.

707 regression checks each in Debug / Release and 11 OpenGL modes passed. `--startup-smoke-test` verified 37 items with the normal start constructor and the real window and session handlers. It covered the first screen, loading, world creation / entering, save failure / retry, title IP join / cancel / error return and GPU release, and PNGs were opened to check the layout at the minimum 960×640. This is not automation of physical mouse / key input or WAN verification, and the existing 20 TPS, inventory and multiplayer regressions were kept. Follow [run logs, screens and limits](validation/startup-ux/README.md). The UI is in English, and Korean fonts and an IME UI were not part of this scope.
