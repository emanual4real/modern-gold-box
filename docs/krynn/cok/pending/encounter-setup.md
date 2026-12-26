# Combat encounter setup: pending work

Related: [completed](../completed/encounter-setup.md), [combat](combat.md), [ECL opcodes](ecl-opcodes.md), [character and items](character-items.md).

Scope: everything from the encounter script commands to the placed battlefield,
and the post-combat and loot screens. Sources: `combatst.pas`, `cbtmap.pas`,
`postcbt.pas` and the encounter commands of `eclvm.pas`.

Statuses come from the [routine mapping](../pascal-routine-mapping.csv), which
holds the full notes, tests and source lines. Combat setup and view were reconciled
with the shared combat code on 2026-12-26. No row is **Verified**.

Each `- [ ]` box is one open item; for a routine, the text after "Open:" is
what remains. `- [x]` marks a finished item kept until it moves to the
completed doc.

## Gameplay gaps to take first

- [x] **Natural attacks.** A creature with nothing readied attacks with its own
      recalculated phase-1 dice (`cbtacts.pas:272-278`), so an ogre rolls 1d10.
      The runtime damage arrays used index 1 for Pascal phase 1 while the
      record mapper stores it at index 0; every reader now uses index 0.
      Phase-2 swings (dragon bites) roll their own phase-2 dice; see
      [combat.md](combat.md).
- [x] **Non-party morale.** Loaded creatures now take their side from the
      record's hostile byte, so friendly records (Sir Ringwald, Maya, Kildirf
      and others in `MON*CHA.DAX`) fight with the party, and the fight setup
      applies the zone base morale (`combatst.pas:537-540`).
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

## Setup path

The game builds every fight in `ChampionsEncounter.Create`
(`ChampionsOfKrynn.Presentation/Combat`): recalculated statistics, sides and
morale from the records and zone, dungeon arenas from the GEO map, overland
arenas with terrain class 15, placement, then a `ChampionsFightSession` on the
shared `CombatLoop`.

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
      the mask callback; confirm and test. Decided (user, 2026-12-25): the port
      applies the result, which the original loses.
- [ ] `eclvm.EclPartySurprise`: party surprise modifiers (Partial,
      `EclPartyEventHandler`). Open: modifier ownership.
- [ ] `eclvm.EclLoadFiles`: load map and wall resources (Partial,
      `EclResourceEventHandler`). Open: disk selection, palette, NEW ECL
      lifecycle.
- [ ] `eclvm.EclTreasure`: scripted treasure (Partial, `DaxItemBlockCodec`).
      Open: runtime acceptance.
- [ ] `eclvm.EclCombat`: run the fight and apply the result (Partial,
      `ChampionsEncounter`). Open: acceptance; post-fight redraws.

## Arena generation and placement

All ten `combatst.pas` routines listed here before are still **Partial** in the
routine mapping. Arenas come from `DungeonArenaGenerator` and
`WildernessArenaGenerator`; placement from `ChampionsPlacement` and the shared
`CombatPlacement`.

- [ ] Overland zone terrain selection (always class 15).
- [ ] `combatst.InitCreatureCombatData` and `PlaceAllCreatures`: an unplaced
      party member; `columnOffset` (see [combat.md](./combat.md)).
- [ ] Compare the dungeon and wilderness generators with the original, including
      the wall-corner combinations (`DecorateCell`, `FillCornerNorthWest`,
      `FillCornerNorthEast`).

## Arena map and view

The `cbtmap.pas` routines are now the shared `CombatMap`, `CombatScroll` and
`ModernGoldBox.Presentation.CombatView`.

- [ ] `cbtmap.CombatIconVisible`: not connected for CoK's rules.
- [ ] `cbtmap.CreatureDowned`: the sound and pause outside a fight.
- [ ] Update the routine mapping: 12 rows are **Partial** and `RedrawArenaCell`,
      `UpdateCombatMapTile` and `CalcGridDeltas` are Not started, though the
      shared view may cover them.
- [x] `cbtmap.SetCombatPalette`, `SetNoncombatPalette`, `PrimeCbtMap`: Not
      applicable (2026-12-20); reason in the routine mapping.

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
      `ChampionsFightSession`). Open: copy-failure path.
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
- [x] `postcbt.PrimePostCbt`: Not applicable (2026-12-20); reason in the routine mapping.
