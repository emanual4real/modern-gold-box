# `pathing.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/pathing.pas` (316 lines)
- DKK: `origin source/death-knights-of-krynn/src/pathing.pas` (313 lines)

Findings come from reading both units and comparing the tables, records, icon footprints and compiler settings
they use. Nothing was run.

## Summary

**The line walking and targeting rules are the same.** The diff is renamed types, fields and constants, and
reformatting. One terrain table entry that the unit reads differs.

| Routine | CoK lines | DKK lines | Result | C# today (`ModernGoldBox.Core`) |
| --- | --- | --- | --- | --- |
| `SignOf` | 69-77 | 99-107 | Same | `GridLineWalker` |
| `SortTargets` | 81-102 | 76-96 | Same | `GridTargetListBuilder` |
| `PathFind` | 104-116 | 109-121 | Same | `GridLineWalker`, `GridPathStepper` |
| `NextPathStep` | 118-168 | 123-164 | Same | `GridLineWalker`, `GridPathStepper` |
| `WalkLine` | 170-209 | 166-200 | Same code; terrain data differs | `GridLineWalker` |
| `IsDirToward` | 211-243 | 202-239 | Same | `GridDirectionPolicy` |
| `BuildTargetList` | 245-313 | 241-311 | Same | `GridTargetListBuilder` |
| `PrimePathing` | 65-67 | none | CoK only; empty, loads the overlay | none (not needed) |

No routine exists only in DKK.

## What was checked outside the unit

| Item | Result |
| --- | --- |
| Step direction table (`dirByDelta`, `directionMatrix`) | Same values |
| Direction offsets (`dirDeltaX`/`Y`, `directionX`/`Y`) and `C_Dir` directions | Same values |
| "Any direction" value | 255 in both; a literal in CoK, `anyDirection` in DKK |
| Icon footprints (`iconDelta`, `GetIconTileDelta`) | Same |
| Walk and target records | Same field types |
| Range and overflow checking | Off in both |
| Arena size | 50 by 25 in both |
| Terrain `clearance` and `blocking`, entries 1 to 65 | Only entry 37 differs |
| Terrain table length | 65 in CoK, 69 in DKK |

## Terrain differences

| Terrain entry | CoK | DKK |
| --- | --- | --- |
| 37 (icon 5) | Movement 255, blocking 2 | Movement 1, blocking 0 |
| 66 to 69 | Do not exist | New; blocking 0 |

With entry 37, a CoK line of sight stops and the cell cannot be entered. In DKK neither applies. DKK also
tests for icon code 37 (a different number) in `combatst.pas:376-422`; that was not examined.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| P-1 | Terrain entry 37 | Impassable, blocks sight | Open | **Decided** (user, 2026-12-24): Both: per-game terrain data, no change in either game |

If each game keeps its own terrain table, P-1 is data and needs no rule choice.

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| P-D1 | `IsDirToward` leaves its result unset for a direction from 9 to 254 | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |

The callers found by search pass 0 to 7 or 255 where the value is visible, so this may never happen.

## Noticed in a caller

CoK `cbtacts.pas:1190` passes `(area and $F) shr 4` as the range to `BuildTargetList`, which is always 0. The
matching DKK call passes `targeting shr 4` (`cbtacts.pas:1137`). This belongs to the `cbtacts.pas`
comparison, so it has no decision row here. The C# port already keeps the CoK behavior and labels it a source defect
(`docs/krynn/cok/completed/combat-spells.md`).

## Implications for sharing

The four `Grid*` classes can serve both games unchanged. Only the terrain table is per game.

## Not compared

The callers, apart from the two points above, and `CbtMap` beyond `GetIconTileDelta`.

## Implemented

- 2026-12-25: both games use the shared `ModernGoldBox.Core` routines in the Summary table. DKK's duplicate `PathingRules` is removed. P-D1: `GridDirectionPolicy.IsToward` answers False for a direction from 9 to 254 in both games (`GridDirectionPolicyTests`).
