# Slot inventory and crafting

Phase 05, .NET 10. The real game uses the slot inventory. The [validation record](validation/phase05/README.md) keeps the Debug / Release regression, native UI and CPU measurements.

## Slots and counts

Of the 36 slots of `PlayerInventory`, 0–8 are the hotbar and 9–35 the bag. The 4 input slots of 2×2 personal crafting, the 9 input slots of 3×3 crafting-table crafting and the mouse-held Cursor are separate. Each stack has a persistent `ContentId` and a positive count. `ItemDefinition.MaxStack` is validated as 1–1024 at registration, with a default of 64, and real slots follow the registered limit. A read-only slot list is exposed and changes go through the model API.

The old total-count format holds far more material than 36 slots. During migration each stack is placed with the settings' hotbar first and the remainder is kept in Reserve. A new game also keeps the total of the old starting materials and leaves the 27 bag slots empty. You can move an owned stack from the block library to the hotbar, or take it out of the reserve. If the slots are full and the material to swap in is only in the reserve, you must free space first. The purpose is to preserve overflow from migration and automatic part recovery; ordinary mining is never sent to an unlimited reserve.

Ordinary mining first checks whether the wires / levers that would fall off together with the ore can be held too. If there is no room the block is not destroyed. Placing consumes one from the real selected hotbar slot; you cannot place using only counts in crafting materials, the cursor or the reserve. Middle-click and library selection move owned material and never create counts.

## Controls

| Input | Action |
|---|---|
| E | Open / close the personal inventory and 2×2 crafting window |
| Right-click a crafting table | Open the 3×3 crafting window of the nearby table. Shift right-click keeps the existing placing action |
| Left click | Pick up, merge or swap with another stack |
| Right click | Pick up half, place one |
| Left drag | Distribute evenly over visited compatible slots |
| Right drag | Place one in each visited slot |
| Shift click | Hotbar ↔ bag, crafting input → carried slots |
| Click the result | Receive the result on the cursor and consume materials |
| Shift-click the result | Craft into carried slots as far as space and materials allow |
| Q / Ctrl+Q | Drop one / the whole stack. In a window it uses the cursor or the slot you point at |
| LIBRARY / INVENTORY | Switch between the old search / category block library and the slot screen |

The frame's mouse state is passed to `InventoryGesture` as slot identifiers. Visiting the same slot twice distributes only once. A gesture in progress is cancelled when switching window / world, and an item already held stays on the cursor. The crafting inputs and cursor are kept and saved even when the window is closed. Opening another crafting table lets you reuse the same personal 3×3 input.

## Crafting and JSON

`Assets/recipes.json` is copied to the build and publish output (and embedded in the executable as well). The 34 default recipes are 8 kinds of log → planks, 8 kinds of planks → sticks / crafting table, 4 compress / decompress pairs of ore blocks, stone bricks and sandstone. They are prototype recipes that use the current game's block materials, and add no smelting or tool durability.

`RecipeBook.LoadJson` rejects duplicate names, unregistered ingredients / results and invalid sizes, keys and counts. The file is at most 1 MiB and there are at most 4096 recipes. A shaped recipe trims blank space of a 1–3 row / column pattern and compares it shifted and mirrored; a shapeless recipe is compared as an exact multiset, including cases where the same ingredient is needed several times. Extra input outside the recipe is not allowed. Tags, substitute materials, smelting recipes and runtime file watching do not exist yet.

```json
[
  {
    "id": "example:stone_square",
    "type": "shaped",
    "pattern": ["SS", "SS"],
    "key": { "S": "blockcircuit:stone" },
    "result": { "item": "blockcircuit:stone_bricks", "count": 4 }
  },
  {
    "id": "example:oak_planks",
    "type": "shapeless",
    "ingredients": ["blockcircuit:oak_log"],
    "result": { "item": "blockcircuit:oak_planks", "count": 4 }
  }
]
```

A preview never changes counts. When the result is taken, the inputs are looked up again and the material deduction and output space are verified on a detached candidate inventory before being applied at once. If the result cursor holds another material or the destination is full, no materials are consumed. Repeated crafting is limited to 1024 times per request.

## Dropping and saving

A dropped item is a bounded world pickup that has a GUID, string ID, count, position and a pickup-allowed tick. There are at most 4096, and if creating one fails the inventory is not reduced. On the game's 20 TPS path, after 20 ticks, when you come within 1.5 blocks, free carrying space is checked and the item is collected only once. If there is no space, or the mod is missing, it is kept as it is. It is not collected in an unloaded column.

At this stage a pickup is a still record shown as a small colored cube. Gravity, throw trajectories, world collision, automatic despawning and a general entity engine were left to Phase 09. There is no timer that arbitrarily deletes stored crafting materials or dropped items.

An optional `ItemInventory` is added to the v3 portable snapshot and the v4 manifest. Player holds Slots / Craft2 / Craft3 / Cursor / Reserve, and Drops is the array of world pickups. The existing `Counts` keeps the total of slots, inputs, cursor and reserve and does not include Drops that have not been picked up. If the two representations disagree the file is rejected before loading. Array sizes, stack limits, coordinates, counts and duplicate GUIDs are validated before the active world is replaced. Existing v1 / v2 / v3 / v4 are still read, and a v2 with the original 180 slots can also be read after the crafting table was added. The first v4 slot save keeps the existing file separately as `backups/*-legacy-v4-*.json` and also copies the referenced chunks into that backup's .chunks folder.

An unknown item keeps its ID, count and slot position. While the mod is missing it cannot be used for crafting, placing or dropping, and after recovery it can be used as the original item. A save that exceeds a registered item's limit is rejected, and a missing item is kept up to the registration API maximum of 1024.

The old `World.Inventory` array is a compatibility view of total counts. Directly modifying the array in real slot mode would disagree with the slots, so saving is refused. The existing finite worlds of tools and tests can be migrated explicitly with `EnableSlotInventory()`. In slot mode use `World.Items`.

Undo of placing and mining also restores the slot layout. Any other slot operation, crafting, dropping or picking up clears the earlier edit history to prevent duplicating counts. An asynchronous save copies the slots, crafting, cursor and pickups separately on the owner thread, and the worker thread never queries the real inventory.
