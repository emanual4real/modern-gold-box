# Combat encounter setup: pending work

Related: [completed](../completed/encounter-setup.md), [combat](combat.md), [ECL opcodes](ecl-opcodes.md), [character and items](character-items.md).

Scope: everything from the encounter script commands to the placed battlefield,
and the post-combat and loot screens. Sources: `combatst.pas`, `cbtmap.pas`,
`postcbt.pas` and the encounter commands of `eclvm.pas`.

Statuses come from the [routine mapping](../pascal-routine-mapping.csv), which
holds the full notes, tests and source lines. Only the production wiring listed
in the pending file was checked against the C# code. No row is **Verified**.

## Summary

| Area | Implemented | Partial | Not started |
|---|---|---|---|
| Encounter script commands | 0 | 9 | 0 |
| Arena generation and placement | 13 | 10 | 0 |
| Arena map and view | 2 | 12 | 6 |
| Post-combat and loot screens | 1 | 11 | 1 |
| **Total** | 16 | 42 | 7 |

## Gameplay gaps to take first

- [x] **Natural attacks.** A creature with nothing readied attacks with its own
      recalculated phase-1 dice (`cbtacts.pas:272-278`), so an ogre rolls 1d10.
      The runtime damage arrays used index 1 for Pascal phase 1 while the
      record mapper stores it at index 0; every reader now uses index 0.
      Phase-2 swings (dragon bites) still roll the phase-1 profile; see
      [combat.md](combat.md).
- [x] **Non-party morale.** Loaded creatures now take their side from the
      record's hostile byte, so friendly records (Sir Ringwald, Maya, Kildirf
      and others in `MON*CHA.DAX`) fight with the party, and `CombatScreenSession`
      passes the zone base morale to `PlaceAll` (`combatst.pas:537-540`).
- [x] **Enemy hit-point scaling.** Enemies loaded by LOAD MONSTER have their
      hit points scaled by (zone0 `dungeonLevel` + 1) div 4 on levels 1–5,
      read when the group loads (`eclvm.pas:258-265`). `dungeonLevel` is the
      difficulty setting (`KrynnWorldState.Difficulty`).
- [x] **Encounter menu.** ENCOUNTER and PARLAY run as paused menus; their
      remaining gaps are in [ecl-opcodes.md](ecl-opcodes.md).
- [x] **Loot menu.** Money dropped from View joins the treasure; Detect's
      spell messages show in the message window (`magic.pas:2611-2618`); Up and
      Down change the character in the Take menu; the item list pages with
      Next/Prev.

## Two setup paths

`CombatScreenSession` (MonoGame) and `EclCombatEventHandler` (headless, used by
`UnifiedGameLoopAcceptanceTests`) each set up encounters. In `CombatScreenSession`
these are connected:

- Weapon profiles and readied items from the loaded item catalog. Without a
  catalog it falls back to fixed profiles.
- Equipment recalculation for every combatant before combat.
- Surprise mask, zone base morale for hostiles and non-party allies,
  movement modifier and flee direction from the ECL and exploration state.
- Each loaded creature's side from its record's hostile byte.
- Dungeon arenas from the current GEO map and overland arenas with source
  terrain class 15.

`EclCombatEventHandler` takes its arena and placement policies from the caller,
so gaps recorded against it in [ecl-map.md](ecl-map.md) do not always apply to
play.

## Encounter script commands

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `eclvm.EclLoadMonster` | Load a monster group | Partial | `EclEncounterState.LoadMonster`, `EclCombatEncounterFactory` | Undead count, icon-slot loading |
| `eclvm.EclSetupMonster` | Set up the encounter | Partial | `EclEncounterState.SetupMonster` | Presentation |
| `eclvm.EclApproach` | Monsters approach | Partial | `EclEncounterState.Approach` | Note names no gap beyond the state; confirm and test |
| `eclvm.EclClearMonsters` | Clear monsters and treasure | Partial | `EclEncounterState.Clear` | Undead count and icon-slot reset |
| `eclvm.EclSurprise` | Surprise result | Partial | `EclEncounterState.SetSurpriseMask` | Note names only the mask callback |
| `eclvm.EclPartySurprise` | Party surprise modifiers | Partial | `EclPartyEventHandler` | Modifier ownership |
| `eclvm.EclLoadFiles` | Load map and wall resources | Partial | `EclResourceEventHandler` | Disk selection, palette, NEW ECL lifecycle |
| `eclvm.EclTreasure` | Scripted treasure | Partial | `DaxItemBlockCodec` | Runtime acceptance |
| `eclvm.EclCombat` | Run the fight and apply the result | Partial | `EclCombatEventHandler` | Acceptance; post-fight redraws |

## Arena generation and placement

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `combatst.CombatStart` | Start combat | Partial | `CombatSession.Start` | Effect priming and cleanup |
| `combatst.InitCreatureCombatData` | Per-creature combat state | Partial | `CombatSession.Start`, `CombatPlacementService` | Morale is skipped by the arena-less fallback |
| `combatst.BuildDungeonArena` | Dungeon arena | Partial | `DungeonArenaGenerator` | Reference comparison |
| `combatst.DecorateCell` | Dungeon decoration | Partial | `DungeonArenaGenerator` | Wall-corner combinations, observation |
| `combatst.FillCornerNorthWest` | Dungeon corner | Partial | `DungeonArenaGenerator` | Only representative paths are tested |
| `combatst.FillCornerNorthEast` | Dungeon corner | Partial | `DungeonArenaGenerator` | Reference comparison, corner coverage |
| `combatst.BuildWildernessArena` | Overland arena | Partial | `WildernessArenaGenerator.Generate` | Persistence and resource loading |
| `combatst.LoadCombatTileSet` | Terrain table and tiles | Partial | `CombatArenaState` | Note names no open rule gap |
| `combatst.FindPlacement` | Find a free cell | Partial | `CombatPlacementService` | Wall-state traversal coverage |
| `combatst.PlaceAllCreatures` | Place both sides | Partial | `CombatPlacementService` | Character-list changes |

## Arena map and view

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `cbtmap.BuildArenaArrays` | Creature grid | Partial | `CombatCreatureGrid.Build` | View coordinates, unplaced party member |
| `cbtmap.CreatureDowned` | Body and skull | Partial | `CombatSession.CreatureDowned` | Outside-combat branch, reference capture |
| `cbtmap.IsValidCreatureLoc` | Can a creature stand here | Partial | `CombatSession.CanOccupyCurrentPosition` | Gate-in does not use it |
| `cbtmap.GetIconSize` | Icon size | Partial | `CombatSession.GetIconSize` | Production record assignments |
| `cbtmap.GetIconTileDelta` | Footprint tiles | Partial | `GridIconFootprint` | Source index defects |
| `cbtmap.ViewCoordsValid` | Inside the view | Partial | `CombatViewportState.Contains` | Display-buffer spans |
| `cbtmap.CombatIconVisible` | Is an icon visible | Partial | `CombatViewportState` | View-buffer spans |
| `cbtmap.ScrollView` | Scroll the view | Partial | `CombatViewportState` | Repaint and cursor drawing |
| `cbtmap.BuildViewBuffer` | Draw the view | Partial | `CombatViewportState` | Tile blit buffers |
| `cbtmap.SetCreatureFacing` | Facing | Partial | `CombatScreenSession.MoveCurrent` | Erase/redraw spans |
| `cbtmap.DisplayMapViewCentered` | Centre on a creature | Partial | `CombatViewportState` | Cursor size, info panel |
| `cbtmap.DrawCursorCell` | Cursor | Partial | `CombatScreenSession.FocusedPosition` | Original cursor and underlay |
| `cbtmap.SetCombatPalette` | Combat palette | Not started | – | Empty in the source (`cbtmap.pas:174-180`); likely Not applicable |
| `cbtmap.SetNoncombatPalette` | Noncombat palette | Not started | – | Empty in the source; likely Not applicable |
| `cbtmap.RedrawArenaCell` | Redraw a cell | Not started | – | Not mapped |
| `cbtmap.UpdateCombatMapTile` | Update a tile | Not started | – | Not mapped |
| `cbtmap.CalcGridDeltas` | View deltas | Not started | – | Not mapped |
| `cbtmap.PrimeCbtMap` | Overlay priming | Not started | – | No .NET equivalent |

## Post-combat and loot screens

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `postcbt.PostCombat` | Post-combat flow | Partial | `GameLoopSession` | Runtime acceptance |
| `postcbt.DetermineCombatResults` | Who survived | Partial | `PostCombatResolver.Resolve` | Complete effect callbacks |
| `postcbt.PostCombatCreatureCleanup` | Remove creatures | Partial | `PostCombatResolver.CompleteCreatureCleanup` | Creature ownership, callbacks |
| `postcbt.DetermineLootExp` | Collect loot and XP | Partial | `PostCombatLootCollector` | Item naming, loot persistence |
| `postcbt.NpcTreasureShare` | NPC shares | Partial | `NpcTreasureShareService` | Comparison with the original screen |
| `postcbt.BankPoolClone` | Return disarmed weapons | Partial | `CombatSession.BankDisarmedWeapon` | Copy-failure path |
| `postcbt.PostCombatSummary` | Summary screen | Partial | `PostCombatScreenSession.SummaryLines` | Comparison with the original screen |
| `postcbt.LootMenu` | Loot menu | Partial | `PostCombatScreenSession`, `NoncombatCastMessages` | Party-list layout and mouse input not compared |
| `postcbt.LootTakeMenu` | Take money or items | Partial | `PostCombatScreenSession` | Comparison with the original screen |
| `postcbt.LootTakeItemMenu` | Take items | Partial | `PostCombatScreenSession` | Requires an item catalog |
| `postcbt.LootTakeItemSelection` | Item list | Partial | `PostCombatScreenSession` | `inUse` labels (Item has no `inUse` byte), mouse picks |
| `postcbt.PrimePostCbt` | Overlay priming | Not started | – | No .NET equivalent |
