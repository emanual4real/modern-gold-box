# `cbtmap.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/cbtmap.pas` (630 lines)
- DKK: `origin source/death-knights-of-krynn/src/cbtmap.pas` (713 lines)

Findings come from reading both units, the terrain table and constants, and the calls behind the points below.
Nothing was run.

## The differences behind most of the others

- **DKK draws clouds and bodies over the ground beneath them.** It adds `DrawTerrainCell` and
  `ResolveTerrain` for this. CoK draws the cloud or corpse cell's own tile.
- **The cloud types differ.** CoK has acid pool (29), stinking cloud (30) and corpse (31). DKK has cloudkill
  (28), stinking cloud (29) and corpse (31).

## Summary

| Routine | CoK lines | DKK lines | Result | C# today |
| --- | --- | --- | --- | --- |
| `GetIconTileDelta` | 153-161 | 147-154 | Same | `GridIconFootprint` (Partial) |
| `CalcGridDeltas` | 164-172 | 157-164 | Same | none |
| `SetCombatPalette`, `SetNoncombatPalette` | 174-180 | 166-172 | Same (empty) | none |
| `DrawCursorCell` | 186-211 | 226-250 | Same steps; other cursor icon (25, 28) | `MonoGameCombat` (Partial) |
| `RedrawArenaCell` | 213-228 | 252-267 | Same | none |
| `BuildArenaArrays` | 230-247 | 269-286 | Same | `CombatCreatureGrid` (Partial) |
| `GetArenaContents` | 249-258 | 288-297 | Same | `CombatSession` |
| `UpdateCombatMapTile` | 260-288 | 299-326 | Same; draws through `DrawTerrainCell` | none |
| `ViewCoordsValid` | 290-296 | 328-334 | Same | `CombatViewportState` (Partial) |
| `CombatIconVisible` | 298-323 | 336-360 | Same | `CombatViewportState` (Partial) |
| `BuildViewBuffer` | 331-384 | 368-416 | Same view rule | `CombatViewportState` (Partial) |
| `ScrollView` | 386-412 | 418-444 | Differs: which creatures are redrawn | `CombatViewportState` (Partial) |
| `SetCreatureFacing` | 414-434 | 446-463 | Same | `CombatScreenSession` (Partial) |
| `CombatCellX`, `CombatCellY`, `GetIconSize`, `CombatSlot` | 436-466 | 465-493 | Same | `CombatantState`, `CombatSession` |
| `ProbeDirection` | 468-514 | 495-534 | Differs: clouds | `CombatSession.ProbeDirection` |
| `CreatureDowned` | 516-574 | 536-592 | Differs | `CombatSession.CreatureDowned` (Partial) |
| `IsValidCreatureLoc` | 576-617 | 594-632 | Same code; probe results differ | `CombatSession` (Partial) |
| `DisplayMapViewCentered` | 619-627 | 634-642 | Same | `CombatViewportState` (Partial) |
| `DrawTerrainCell` | none | 180-220 | DKK only | none |
| `ResolveTerrain` | none | 644-666 | DKK only | none |
| `DirectionBetween`, `DirectionToward` | in `charhlp.pas` | 676-711 | Same as CoK `DirTowardTarget` | `CombatGeometry.DirectionToward` |
| `PrimeCbtMap` | 147-151 | none | CoK only; loads overlays | none (not needed) |

## Shared routines with differences

### `ScrollView`

After a full redraw, CoK draws creatures that are in play **or exploded**. DKK draws only enabled creatures.

### `ProbeDirection`

Same in both: the footprint walk, the adjacent creature, off-arena as terrain 0, and the highest movement
cost winning from a start of terrain 23.

| Behavior | CoK | DKK |
| --- | --- | --- |
| First flag | Stinking cloud | Stinking cloud |
| Second flag | Acid pool | Cloudkill |
| Cloud cells in the dominant terrain | Left out | Compete like any terrain |
| Flags after an off-arena cell | No longer set | Still set |

With the CoK rule, a footprint entirely on clouds reports terrain 23. DKK reports the cloud.

### `CreatureDowned`

| Behavior | CoK | DKK |
| --- | --- | --- |
| Already recorded body | Tests one unset entry (source defect) | Tests entries 1 to 8 |
| Terrain saved with the body | The cell as it is | `ResolveTerrain`: the ground beneath |
| Cells not replaced by a corpse | Stinking cloud | Stinking cloud and cloudkill |
| Cleared afterwards | Initiative, movement, casting, guarding | Initiative, movement, guarding |
| Skull animation row | 24 | 23 |
| Sound | `SoundDrv` | `Music` |

### `IsValidCreatureLoc`

The code is the same, but it reads `ProbeDirection` and writes the saved body terrain, so both differences
above carry into it. The only calls with `moving` set are revivals: CoK `fxengine.pas:1083-1104`
(`ReviveDeadCreature`) and DKK Stone to Flesh (`magic.pas:2154-2176`).

The DKK caller restores the cell and removes the body entry, closing the gap, before it calls this routine.
CoK relies on this routine, which blanks the entry and leaves `downedCount` unchanged.

## Terrain table

This unit reads movement cost, so more entries matter here than in [pathing.md](pathing.md). Entry numbers are
indexes into the terrain table.

| Entries | CoK cost | DKK cost |
| --- | ---: | ---: |
| 37 | 255 | 1 |
| 44, 65 | 1 | 2 |
| 48, 49, 52, 53 | 2 | 1 |
| 55, 56, 57, 64 | 1 | 255 |
| 61, 62 | 4 | 1 |
| 63 | 4 | 255 |

Entries 66 to 69 exist only in DKK. What each entry depicts in either game was not checked.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided. "Proposed" is DKK unless a CoK-only feature needs to stay.

| ID | Difference | CoK | DKK | What the player sees | Proposed | Decision |
| --- | --- | --- | --- | --- | --- | --- |
| CM-1 | Clouds and bodies on the map | The cloud or corpse is a tile of its own that replaces the ground | The cloud or corpse icon is drawn over the ground beneath (`DrawTerrainCell`, `cbtmap.pas` DKK 180-220) | A corpse or a cloud shows the grass, floor or water under it instead of a flat tile | DKK | **Decided** (user, 2026-12-24): DKK |
| CM-2 | Creatures redrawn after the view scrolls (`ScrollView`, CoK 386-412, DKK 418-444) | Creatures that are in play **or exploded** | Enabled creatures only | In CoK a creature that has just exploded (CoK's explosion effect) stays drawn after a scroll; in DKK it would vanish. DKK has no exploded state | Both: redraw exploded creatures wherever the game has them | **Decided** (user, 2026-12-24): Both (exploded creatures are redrawn where a game has them) |
| CM-3 | Cloud cells when the footprint's terrain is picked (`ProbeDirection`, CoK 468-514, DKK 495-534) | Left out, so a creature entirely on cloud cells reports plain terrain 23 | Count like any other terrain, so the cloud is the answer | A big creature standing in a cloud uses the cloud's movement cost and flags in DKK; in CoK the cloud is ignored for movement cost | DKK | **Decided** (user, 2026-12-24): DKK |
| CM-4 | The second cloud flag from the probe | Acid pool | Cloudkill | Which cloud blocks or hurts when a creature tries to enter. Acid pools are CoK content and Cloudkill is DKK content (EH-7, MG-1) | Both: the probe knows both clouds | **Decided** (user, 2026-12-24): Both (the probe knows both clouds) |
| CM-5 | Terrain saved under a body (`CreatureDowned`, CoK 516-574, DKK 536-592) | The cell as it is, so a body on a cloud saves the cloud | The ground beneath (`ResolveTerrain`, DKK 644-666) | When a body on a cloud is raised or removed, DKK puts the real ground back; CoK could put the cloud back | DKK | **Decided** (user, 2026-12-24): DKK |
| CM-6 | Queued spell when a creature goes down (`cbtmap.pas` CoK 571, none in DKK) | The creature's queued spell is cleared (`spellCast := 0`) | Not cleared there; DKK clears it only when the spell fires or the turn begins (`combat.pas:285`, `cbtacts.pas:278`) | A caster killed or knocked out while waiting on a slow spell: in DKK the old spell could still be queued if the caster is revived in the same fight. Not traced to a visible case | DKK, with a test | **Decided** (user, 2026-12-24): DKK |
| CM-7 | Cursor icon (25 or 28) and skull animation row (24 or 23) | 25, 24 | 28, 23 | Each game's own art | Both: per-game data | **Decided** (user, 2026-12-24): Both: per-game data |
| CM-8 | Terrain movement costs (table above) | CoK table | DKK table | Which tiles can be crossed and at what cost in each game's own maps | Both: per-game data | **Decided** (user, 2026-12-24): Both: per-game data |

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| CM-D1 | The recorded-body check indexes with an unset variable | CoK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CM-D2 | Revivals leave blank body entries, so `downedCount` can pass the 8-entry table after many downings in one fight | CoK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CM-D3 | `CombatSlot` runs past the table with no combatants or more than 72 | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CM-D4 | Stone to Flesh writes the ground beneath into a cell still under a cloud (possible defect) | DKK | Keep (user, 2026-12-23): not reproduced; the user will raise it if they see it in play |

CM-D2 and CM-D4 come from reading the code paths; neither was reproduced.

## Implemented

- 2026-12-25, CM-3 and CM-4: `ModernGoldBox.Core.Combat.CombatTerrainProbe` holds DKK's `ProbeDirection` (`cbtmap.pas:495-534`). DKK's `CombatMovement.Probe` and CoK's `CombatSession.ProbeDirection` call it. In CoK, stinking cloud and acid pool tiles now compete for the costliest terrain, and their flags are still set after an off-arena tile. Movement costs do not change, because the cloud entries cost 1.
- 2026-12-25, CM-6: CoK's `CombatSession.CreatureDowned` keeps the queued spell. Damage usually clears it first ("lost a spell", `cbtacts.pas:338-343`), and the next round's start clears it (`cbtacts.pas:215`). So the change shows only for a creature downed without damage.
- 2026-12-25, CM-5: with DKK's cloud record (MG-5), CoK's `CombatSession.RecordBody` saves the ground beneath a cloud.
- Not yet: CM-1, CM-2 and CM-7 are drawing and move with the combat view (C10).

## Implications for sharing

- The grid, footprint, visibility and view window rules can be one implementation.
- `ProbeDirection` and `CreatureDowned` need per-game cloud rules.
- `ResolveTerrain` depends on DKK's cloud list, so it belongs with the DKK cloud spells.
- `DirectionToward` is already in C# and serves both.

## Not compared

`MapTiles` and `Blit` drawing, the sound routines, the cloud spells that build `cloudList`, and the other
callers of `ProbeDirection`.
