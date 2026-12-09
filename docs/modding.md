# Mod API

A C# API that uses the same structure and names as Fabric. **Java Fabric mods (jars) cannot run.** The game is C#, so mods are .NET 10 DLLs.

## Installing

Put the mod DLL in `%LOCALAPPDATA%\BlockCircuit\mods` and restart the game. The title screen shows the number of loaded mods and problems, and `game.log` has the details. Mods are ordinary code running with the player's permissions, so only install ones you trust.

## Building one

`examples/ruby-mod/` is a complete example.

```powershell
dotnet build examples/ruby-mod -c Release
Copy-Item examples/ruby-mod/bin/Release/net10.0/RubyMod.dll "$env:LOCALAPPDATA/BlockCircuit/mods/"
```

| Fabric | Here |
|---|---|
| `fabric.mod.json` inside the jar | `fabric.mod.json` embedded in the DLL (`schemaVersion`, `id`, `version`, `name`, `environment`, `entrypoints.main/client`, `depends`) |
| `ModInitializer`, `ClientModInitializer` | interfaces with the same names |
| `Identifier.of` | `Identifier.Of` |
| `Registry.register(Registries.BLOCK, …)` | `Registry.Register(Registries.BLOCK, …)`, `Registries.ITEM` |
| `ServerTickEvents.START/END_SERVER_TICK` | same names |
| `PlayerBlockBreakEvents.BEFORE/AFTER` | same names; `BEFORE` cancels when it returns `false` |
| `UseBlockCallback.EVENT` | same name; fires only for levers and `.Interactable()` blocks |
| `data/<modid>/recipe/*.json` | `crafting_shaped`, `crafting_shapeless` |
| `assets/<modid>/textures/block/<name>.png` | 16×16, applied automatically to the block with the same name |

- The game id in `depends` is `blockcircuit` (currently 0.6.0). Version conditions are `*`, `1.2.3`, `>=`, `>`, `<=` and `<`, joined with spaces.
- Registration is only possible inside `OnInitialize`. Registering a block also creates an item with the same id.
- Change the world with `world.Get` and `world.SetBlockState`.
- Events fire only in single-player and on the host. A listener that throws is removed and logged.
- A mod whose initialization fails or whose dependencies are missing is skipped.
- Multiplayer connections require the same block, item and recipe set.
- If you remove a mod, its blocks in the world simply look like Stone, and the original id stays in the save.
- Up to 256 blocks, built-ins included, can have textures applied.

## Not supported

Mixins (altering game code), block entities, mobs and entities, commands, GUIs, item textures and mod settings screens.
