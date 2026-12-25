# `combatst.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/combatst.pas` (878 lines)
- DKK: `origin source/death-knights-of-krynn/src/combatst.pas` (867 lines)

Findings come from reading both units, the terrain tables and the callers named below. Nothing was run.

## Differences that matter most

- **Wilderness rivers.** CoK's wilderness arena can never get a river. DKK's can, set by a script flag, and it blocks
  movement except at fords.
- **Surrounding the party.** DKK scripts can make monsters arrive from several directions. CoK monsters always come
  from the direction the party faces.
- **Quick-fight magic.** CoK turns it off at the start of each fight. DKK leaves it as it was.

The dungeon arena and the search for a free square are effectively the same.

## Summary

| Routine | CoK lines | DKK lines | Result | C# today |
| --- | --- | --- | --- | --- |
| `PlotCell`, `WallBetween`, `GetWallKind`, `BuildDungeonArena`, `DrawFloorWestWall`, `DrawNorthWall` | 49-58, 110-190, 336-350 | 20-29, 77-150, 280-296 | Same | Implemented or Partial |
| `DecorateCell` | 64-102 | 35-69 | Same | Partial |
| `FillCornerNorthWest`, `FillCornerNorthEast` | 193-333 | 153-278 | Two floor tiles differ | Partial |
| `TerrainClassOf` / `CurrentCombatTile` | 355-358 | 300-303 | Same idea, separate tables | Implemented |
| `PlaceRiver`, `PlotFord` | 363-398 | 307-355 | Different | Implemented |
| `PlaceTrees` | 402-429 | 359-386 | Different density | Implemented |
| `ScatterFeatures`, `ScatterOneCell` | 433-475 | 390-430 | Different terrain and bands | Implemented |
| `BuildWildernessArena` | 479-495 | 434-450 | Different fill | Partial |
| `LoadCombatTileSet` | 499-514 | 454-476 | DKK keeps tiles loaded | Partial |
| `InitCreatureCombatData` | 519-543 | 481-504 | Same | Partial |
| `QuadFullyOff`, `TryPlaceAt`, `FindPlacement` | 549-715 | 510-672 | Same | Implemented or Partial |
| `PlaceAllCreatures` (and DKK `PrepareCombatOccupancy`) | 721-813 | 677-819 | Different | Partial |
| `CombatStart` | 815-875 | 821-865 | DKK resets less | Partial |

## Shared routines

### Dungeon arena

Walls, floors and event decoration use the same rules and dice. Two corner cases pick a different tile:

| Case | CoK tile | DKK tile |
| --- | ---: | ---: |
| North-west corner: north open, west door, both neighbouring passages open | 13 | 0 |
| North-east corner: north open, the wall above is a door, east open, the east neighbour's wall open | 1 | 7 |

Both tiles in each row are impassable, so only the look differs.

The arena also starts as a different terrain before the cells are drawn: CoK fills it with floor (23, `combatst.pas:488`)
and DKK with the wall terrain 22 (`combatst.pas:290`). The tool and the first reading missed it. It never shows: the 13 by 5
map cells cover every spot (CS-8).

### Wilderness arena

Both games use a fixed terrain class, table entry 15, whose value is 4 in each. That value affects trees and scattered
features.

| | CoK | DKK |
| --- | --- | --- |
| River | Needs class bit `$20` or `$10`; class 4 has neither, so never | When the zone's `combatDecor` is not 0 |
| Tree chance with class 4 | 8 in 100, then 8 in 100 for a one-square bush | 2 in 100, then 2 in 100 |
| Feature score with class 4 | 40 | 40 |

#### Scattered features at score 40

Chance for each open square:

| Result | CoK | DKK |
| --- | ---: | ---: |
| Movement cost 1 | 15% | about 17% |
| Movement cost 2 | 7% | about 3% |
| Impassable | none | about 2.5% |

DKK's figures differ partly because its third band is always 1 wide (CS-D3).

#### The DKK river

The river is six cells wide including both banks, drifts one column per row and is impassable in three of the middle
columns. A ford replaces those with open ground. The ford chance starts at 1 in 20, rises by 1 in 20 for each row
without one and resets after a ford.

CoK has river code (two cells wide, passable at cost 4, fords at 1 in 20), but it never runs.

The C# `EclCombatArenaProvider` already defaults to terrain type 15, so it matches CoK.

### `PlaceAllCreatures`

| | CoK | DKK |
| --- | --- | --- |
| Monster directions | The party's facing only | Any of four, from the script's `combatDirectionFlags`; monsters take them in turn |
| Placement line length for monsters | Half the monsters, rounded up | The monsters split over twice the number of directions, rounded up |
| Distance 0 with monsters from another side | Not possible | Treated as 1 |
| Demo mode | No rule | Distance 2 |
| Out-of-play member in a duel | Takes a square, leaves no body | Not placed |
| A member with status Removed | Taken out of play | No such rule |

`combatDirectionFlags` is the fourth value of DKK's monster setup script command (`eclvm.pas:371`).

### `CombatStart`

Both recalculate every combatant, clear combat records, and run the combat start effects. The round limit is 15 in both.

CoK also clears the quick-fight magic switch (`magicEnabled`). DKK's `magicOn` is cleared only when a game is
initialized (`gameinit.pas:235`), so it carries from one fight to the next. CoK also resets acid pools, other effect
lists and the explosion queue here, which DKK's unit does not do.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| CS-1 | Wilderness rivers | Never | Script controlled | **Decided** (user, 2026-12-24): Both: each game keeps its own wilderness generator |
| CS-2 | Wilderness trees | 8% | 2% | **Decided** (user, 2026-12-24): Both: each game keeps its own tree chance |
| CS-3 | Wilderness features | Slow ground, nothing impassable | Some impassable | **Decided** (user, 2026-12-24): Both: each game keeps its own features |
| CS-4 | Monsters from several directions | No | Yes | **Decided** (user, 2026-12-25): DKK for both. One shared placement routine; CoK's SETUP MONSTER has no fourth value (CoK `eclvm.pas:216`), so CoK always passes no direction flags and its monsters stay in one group ahead of the party. The demo distance stays per game: DKK's demo fights start at distance 2 (`combatst.pas:705`), CoK's at the distance the script asked for (a per-game setting of the shared routine) |
| CS-5 | Out-of-play member in a duel | Takes a square | Not placed | **Decided** (user, 2026-12-25): DKK for both: not placed. No player sees it: neither game ever sets `duelFlag`. All duel code is marked for possible removal later (see "Duel code") |
| CS-6 | Quick-fight magic between fights | Off each fight | Stays as set | **Decided** (user, 2026-12-24): DKK: the quick-fight magic setting stays between fights; Alt-M must toggle it in manual and computer turns of both games |
| CS-7 | Two dungeon corner tiles | 13 and 1 | 0 and 7 | Both: each game keeps its own tile (2026-12-22). The shared builder takes them as a setting |
| CS-8 | What a dungeon arena holds before the map cells are drawn | floor (23) | wall (22) | Both: never visible, the cells cover every spot (2026-12-22) |

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| CS-D1 | The loop that clears `arenaLoc` sizes runs to 255, past its 72 entries, and writes over whatever follows (`combatst.pas:736-737`) | CoK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CS-D2 | The wilderness terrain class is fixed, so the river and most class bits can never apply (`491`) | CoK | Keep (user, 2026-12-23) |
| CS-D3 | The third feature band tests `+ 1` instead of the third chance, and the fourth band takes the rest (`405`) | DKK | Keep (user, 2026-12-23) |
| CS-D4 | The terrain class is fixed here too (`446`); only the river has its own switch | DKK | Keep (user, 2026-12-23) |
| CS-D5 | After loading the wilderness tiles, `wildernessCombatLoaded` is set to 0, so they load again every fight (`465`) | DKK | Fix (user, 2026-12-23): the port loads no wilderness tiles per fight; nothing to reload |

CS-D1 is a case where C# requires a difference: the port cannot write past an array, so it has to stop at 72.

## Implications for sharing

- Done 2026-12-22: dungeon arena generation is shared, `ModernGoldBox.Core.DungeonArenaBuilder` with a
  `DungeonArenaProfile` (fill, the two corner tiles, which terrain is floor). CoK's `DungeonArenaGenerator` is a
  thin wrapper whose output is byte for byte what it was (checked on 60 generated maps, with the same dice drawn),
  and `GeoDungeonArenaSource` moved to `ModernGoldBox.Formats`. DKK's is `CombatArena.ForDungeon`.
- Done 2026-12-22: DKK's wilderness arena is `CombatArena.ForWilderness` (`WildernessArenaBuilder`), written as DKK's
  own code and not shared: its tile numbers, river, tree chance and feature bands differ from CoK's (CS-1 to CS-3),
  and CoK's is left as it was. Nothing in the port calls it yet; the fight setup will, with the zone's `combatDecor`.
- Done 2026-12-22: the square search is shared, `ModernGoldBox.Core.PlacementSearch` (`QuadFullyOff`, `FindPlacement`
  and the ring, quadrant and band tables, equal in both games' `gdconsts.pas`). It takes a probe for one square, so
  `TryPlaceAt` (arena cost and occupancy) and `PlaceAllCreatures` were left with each game until 2026-12-25 (see
  "Shared placement"). The monster distance (set by the encounter menu
  and APPROACH) reaches placement only through `PlaceAllCreatures`, so the shared search cannot affect wait/advance.
- Wilderness generation needs a per-game profile: fill terrain, river shape, tree chance and feature bands.
- The two games' terrain tables are separate, so terrain ids cannot be shared between them.

## Not compared

- Tile graphics.
- Scripts that set `combatDecor`, `combatDirectionFlags` or the duel flag.
- The rest of the terrain tables; [pathing.pas](pathing.md) covers their movement costs.

## Duel code

Decided 2026-12-25 (CS-5): neither game ever sets `GDVars.duelFlag` nonzero. CoK clears it at `gameinit.pas:166, 276` and `eclvm.pas:994`; DKK clears it at `gameinit.pas:174, 287` and `eclvm.pas:986`. Nothing else writes it, and it is a program variable that scripts cannot reach. Every duel branch is unreachable in both games. The port keeps them, marked `DUEL CODE` in the comment on each flag, as a candidate for removal later. Removing them changes nothing a player sees.

The two flags, and what reads them:

- CoK `EclEncounterState.Duel`: `EclCombatRouter`, `EclEncounterEventHandler` (COMBAT with no monsters), `EclCombatEventHandler`, `PostCombatResolver`, `PostCombatExperienceCalculator.CalculateDuelShare`, `PostCombatScreenSession` ("You have won the duel.", "The duelist receives"), `CombatSession.RecordStartingBodies(duel)`, `ExplorationSession.CombatDuel`, `MonoGamePostCombat`, `KrynnGame`.
- DKK `ScriptMachine.DuelFlag`: `ScriptMachine` (COMBAT routing, settle and outcome), `PostCombat.Duel` (experience share, revive, demo removal), `CombatPlacement` (`PlacementSettings.Duel`, CS-5), `ScriptEvent` (`WonDuel`), `CampLoot` (the duel messages).

`zone0^.mirrorDuel` is a different flag. Scripts can set it; it withholds experience and, in CoK, shows the bank message (PC-5). It is not duel code.

## Shared placement (2026-12-25)

`ModernGoldBox.Core.Combat.CombatPlacement` places the creatures of both games (CS-4, CS-5); DKK's own class and CoK's
`CombatPlacementService` are gone.

- CoK passes no direction flags. `ChampionsPlacement` copies the result onto its combatants, and
  `CombatSession.RecordStartingBodies` still lays the bodies. DKK's `CombatStart` lays its own.
- The demo distance is `ICombatPolicy.DemoMonsterDistance`: 2 in DKK, none in CoK.
- The Removed status exists only in CoK, so CoK marks such a creature (`PlacementCreature.LosesIcon`); DKK never does.
- CoK still gives an icon size of 0 one cell, as the rest of its port does; in DKK it covers none, as in the source.
- The zone's base morale for an ally without one is shared too (`CombatEntryRules.NpcOnEntry`).
- CS-6: `QuickFightMagic` holds the setting outside the fight. CoK keeps it while the program runs. DKK's fights read the same
  kind of setting, shared by every session of a run, but its Alt-M key is still to do (slice C7).

## Done: DKK placement (2026-12-22)

`CombatPlacement.PlaceAll` (first DKK's own, now shared) ports `PlaceAllCreatures`, `PrepareCombatOccupancy` and
`TryPlaceAt` over the shared `PlacementSearch`. Facts worth knowing:

- Each monster takes the next allowed direction in turn, starting after north: `rotation` is increased before it is
  tested. Every change of facing rebuilds the free squares of both teams, so squares the party used come free again;
  the creature grid still stops two creatures sharing a cell.
- An icon size of 0 covers no cell, so it fits anywhere. Sizes 5 to 7 read past the source's table; the port treats
  them like 0 (SOURCE DEFECT note in the code).
- `combatDirectionFlags` with none of bits 0 to 3 set makes the source loop forever (`combatst.pas:766-769`). The port
  keeps the party's facing.
- A monster or ally that finds no square leaves the fight; a party member stays, unplaced.
- Not done: removing a removed creature from the party list and the screen refresh. `InitCreatureCombatData` and
  `CombatStart` are still to do.
