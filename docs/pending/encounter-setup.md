# Combat encounter setup: pending work

Related: [completed](../completed/encounter-setup.md), [combat](combat.md), [ECL opcodes](ecl-opcodes.md), [character and items](character-items.md).

Scope: everything from the encounter script commands to the placed battlefield,
and the post-combat and loot screens. Sources: `combatst.pas`, `cbtmap.pas`,
`postcbt.pas` and the encounter commands of `eclvm.pas`.

Statuses come from the [routine mapping](../pascal-routine-mapping.csv), which
holds the full notes, tests and source lines. Only the production wiring listed
in the pending file was checked against the C# code. No row is **Verified**.

Each `- [ ]` box is one open item; for a routine, the text after "Open:" is
what remains. `- [x]` marks a finished item kept until it moves to the
completed doc.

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
      Phase-2 swings (dragon bites) roll their own phase-2 dice; see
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

- [ ] `eclvm.EclLoadMonster`: load a monster group (Partial,
      `EclEncounterState.LoadMonster`, `EclCombatEncounterFactory`). Open:
      undead count, icon-slot loading.
- [ ] `eclvm.EclSetupMonster`: set up the encounter (Partial,
      `EclEncounterState.SetupMonster`). Open: presentation.
- [ ] `eclvm.EclApproach`: monsters approach (Partial,
      `EclEncounterState.Approach`). Open: the mapping note names no gap
      beyond the state; confirm and test.
- [ ] `eclvm.EclClearMonsters`: clear monsters and treasure (Partial,
      `EclEncounterState.Clear`). Open: undead count and icon-slot reset.
- [ ] `eclvm.EclSurprise`: surprise result (Partial,
      `EclEncounterState.SetSurpriseMask`). Open: the mapping note names only
      the mask callback; confirm and test.
- [ ] `eclvm.EclPartySurprise`: party surprise modifiers (Partial,
      `EclPartyEventHandler`). Open: modifier ownership.
- [ ] `eclvm.EclLoadFiles`: load map and wall resources (Partial,
      `EclResourceEventHandler`). Open: disk selection, palette, NEW ECL
      lifecycle.
- [ ] `eclvm.EclTreasure`: scripted treasure (Partial, `DaxItemBlockCodec`).
      Open: runtime acceptance.
- [ ] `eclvm.EclCombat`: run the fight and apply the result (Partial,
      `EclCombatEventHandler`). Open: acceptance; post-fight redraws.

## Arena generation and placement

- [ ] `combatst.CombatStart`: start combat (Partial, `CombatSession.Start`).
      Open: effect priming and cleanup.
- [ ] `combatst.InitCreatureCombatData`: per-creature combat state (Partial,
      `CombatSession.Start`, `CombatPlacementService`). Open: morale, which
      the arena-less fallback skips.
- [ ] `combatst.BuildDungeonArena`: dungeon arena (Partial,
      `DungeonArenaGenerator`). Open: reference comparison.
- [ ] `combatst.DecorateCell`: dungeon decoration (Partial,
      `DungeonArenaGenerator`). Open: wall-corner combinations, observation.
- [ ] `combatst.FillCornerNorthWest`: dungeon corner (Partial,
      `DungeonArenaGenerator`). Open: tests beyond the representative paths.
- [ ] `combatst.FillCornerNorthEast`: dungeon corner (Partial,
      `DungeonArenaGenerator`). Open: reference comparison, corner coverage.
- [ ] `combatst.BuildWildernessArena`: overland arena (Partial,
      `WildernessArenaGenerator.Generate`). Open: persistence and resource
      loading.
- [ ] `combatst.LoadCombatTileSet`: terrain table and tiles (Partial,
      `CombatArenaState`). Open: the mapping note names no open rule gap;
      confirm and test.
- [ ] `combatst.FindPlacement`: find a free cell (Partial,
      `CombatPlacementService`). Open: wall-state traversal coverage.
- [ ] `combatst.PlaceAllCreatures`: place both sides (Partial,
      `CombatPlacementService`). Open: character-list changes.

## Arena map and view

- [ ] `cbtmap.BuildArenaArrays`: creature grid (Partial,
      `CombatCreatureGrid.Build`). Open: view coordinates, unplaced party
      member.
- [ ] `cbtmap.CreatureDowned`: body and skull (Partial,
      `CombatSession.CreatureDowned`). Open: outside-combat branch, reference
      capture.
- [ ] `cbtmap.IsValidCreatureLoc`: can a creature stand here (Partial,
      `CombatSession.CanOccupyCurrentPosition`). Open: use it for gate-in.
- [ ] `cbtmap.GetIconSize`: icon size (Partial, `CombatSession.GetIconSize`).
      Open: production record assignments.
- [ ] `cbtmap.GetIconTileDelta`: footprint tiles (Partial,
      `GridIconFootprint`). Open: source index defects.
- [ ] `cbtmap.ViewCoordsValid`: inside the view (Partial,
      `CombatViewportState.Contains`). Open: display-buffer spans.
- [ ] `cbtmap.CombatIconVisible`: is an icon visible (Partial,
      `CombatViewportState`). Open: view-buffer spans.
- [ ] `cbtmap.ScrollView`: scroll the view (Partial, `CombatViewportState`).
      Open: repaint and cursor drawing.
- [ ] `cbtmap.BuildViewBuffer`: draw the view (Partial,
      `CombatViewportState`). Open: tile blit buffers.
- [ ] `cbtmap.SetCreatureFacing`: facing (Partial,
      `CombatScreenSession.MoveCurrent`). Open: erase/redraw spans.
- [ ] `cbtmap.DisplayMapViewCentered`: centre on a creature (Partial,
      `CombatViewportState`). Open: cursor size, info panel.
- [ ] `cbtmap.DrawCursorCell`: cursor (Partial,
      `CombatScreenSession.FocusedPosition`). Open: original cursor and
      underlay.
- [ ] `cbtmap.SetCombatPalette`: combat palette (Not started). Open: empty in
      the source (`cbtmap.pas:174-180`); confirm and mark Not applicable.
- [ ] `cbtmap.SetNoncombatPalette`: noncombat palette (Not started). Open:
      empty in the source; confirm and mark Not applicable.
- [ ] `cbtmap.RedrawArenaCell`: redraw a cell (Not started). Open: map it.
- [ ] `cbtmap.UpdateCombatMapTile`: update a tile (Not started). Open: map it.
- [ ] `cbtmap.CalcGridDeltas`: view deltas (Not started). Open: map it.
- [ ] `cbtmap.PrimeCbtMap`: overlay priming (Not started). Open: no .NET
      equivalent; confirm and mark Not applicable.

## Post-combat and loot screens

- [ ] `postcbt.PostCombat`: post-combat flow (Partial, `GameLoopSession`).
      Open: runtime acceptance.
- [ ] `postcbt.DetermineCombatResults`: who survived (Partial,
      `PostCombatResolver.Resolve`). Open: complete effect callbacks.
- [ ] `postcbt.PostCombatCreatureCleanup`: remove creatures (Partial,
      `PostCombatResolver.CompleteCreatureCleanup`). Open: creature ownership,
      callbacks.
- [ ] `postcbt.DetermineLootExp`: collect loot and XP (Partial,
      `PostCombatLootCollector`). Open: item naming, loot persistence.
- [ ] `postcbt.NpcTreasureShare`: nPC shares (Partial,
      `NpcTreasureShareService`). Open: comparison with the original screen.
- [ ] `postcbt.BankPoolClone`: return disarmed weapons (Partial,
      `CombatSession.BankDisarmedWeapon`). Open: copy-failure path.
- [ ] `postcbt.PostCombatSummary`: summary screen (Partial,
      `PostCombatScreenSession.SummaryLines`). Open: comparison with the
      original screen.
- [ ] `postcbt.LootMenu`: loot menu (Partial, `PostCombatScreenSession`,
      `NoncombatCastMessages`). Open: compare the party-list layout and mouse
      input.
- [ ] `postcbt.LootTakeMenu`: take money or items (Partial,
      `PostCombatScreenSession`). Open: comparison with the original screen.
- [ ] `postcbt.LootTakeItemMenu`: take items (Partial,
      `PostCombatScreenSession`). Open: works only with an item catalog.
- [ ] `postcbt.LootTakeItemSelection`: item list (Partial,
      `PostCombatScreenSession`). Open: `inUse` labels (Item has no `inUse`
      byte), mouse picks.
- [ ] `postcbt.PrimePostCbt`: overlay priming (Not started). Open: no .NET
      equivalent; confirm and mark Not applicable.
