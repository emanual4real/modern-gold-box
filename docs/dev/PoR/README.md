# Pool of Radiance: source to C# mapping

This maps the Pool of Radiance routines in
`origin source/poolrad-decomp/` to the C# in `src/`. Each row names the C# that
does the routine's job, or the closest existing code.

| File | Holds |
|---|---|
| [pascal-routine-mapping.csv](./pascal-routine-mapping.csv) | One row per routine. Edit this one. |
| [pascal-function-implementation-tracker.md](./pascal-function-implementation-tracker.md) | The same rows by unit, with counts and owner layers. Generated. |

The porting order and sharing strategy are in [PLAN.md](./PLAN.md), and the open
work in [remaining-work.md](./remaining-work.md).

Regenerate and check the owners with `python3 tools/por_routine_tracker.py`.

## What is covered

The 824 routines of the decompilation's registry (`re/symbols.toml`), including
unit initialisation parts and the sound driver's assembly routines. Borland's
own units (System, Crt, Dos, Overlay) are left out. The main program
(`src/POOL.PAS`) is not in the registry: its sequence (title, code wheel,
character menu, wilderness loop, quit) belongs to the application host and to a
future PoR game module.

## Status

The status values and their requirements are in `CLAUDE.md`. Counts on
2026-12-30:

| Status | Routines |
|---|---:|
| Implemented | 360 |
| Partial | 372 |
| Not started | 6 |
| Not applicable | 86 |

No row is **Verified** yet. **Implemented** and **Verified** name a C# owner and,
in the Test column, a test class or `Class.Method` under `tests/` whose
expectations come from the PoR source; the script checks that both exist.
**Verified** also needs a reference observation or the user's acceptance.

## How much to trust a row

- An **Implemented** row has tests from the PoR source. The points below are
  about rows that are still **Partial**.
- Their pairings were first made by reading each PoR routine's header comment (the first
  170 characters) and matching it to C# class and member names, using the DKK
  and CoK code as the reference. The routine bodies and the C# bodies were not
  compared line by line.
- The tool checks that every cited class and member exists. It cannot check
  that the pairing is right.
- A note that says "confirm" marks a pairing made by effect or by likeness.

## Reading the owner layers

| Layer | What a PoR port can do with it |
|---|---|
| ModernGoldBox | Use it through its host interface or a registered override. |
| Krynn | A PoR project may not depend on it. The code has to move down to `ModernGoldBox.*` once PoR is shown to need it, after comparing the sources. |
| ChampionsOfKrynn, DeathKnightsOfKrynn | Same, but further: it has to move out of a game project first. |

A row with several layers names several owners; the layers column is not in the
order of the owners. Only one counterpart is often listed where CoK and DKK
each have their own.

## Code CoK and DKK could share

Reviewed 2026-12-27. 87 rows named an owner in CoK and in DKK and none in a lower
layer. They were judged from the C# pairs, `tools/pascal_routine_compare.py` and
the recorded comparison decisions. Most Pascal pairs were not compared line by
line, and no PoR routine was compared. Some rows have since been given a shared
or corrected owner, so a count taken now differs.

| Group | Routines |
|---|---:|
| Core rule already shared | 5 |
| Ready to merge | 10 |
| Shareable with more work | 14 |
| Script engine | 40 |
| Keep separate | 14 |
| Pairing was too vague or wrong | 4 |

- **Core rule already shared:** `ComputeThiefSkills`, `MovementRange`,
  `AwardExperience`, `BuildSpellList`, `MaxHitPoints` (both games use DKK's
  rule, decided 2026-12-27). Their rows now cite the shared class.
- **Ready to merge:**
  - `LoadSpriteList`, `ShowEncounterPicture`, `Show3DSprite`, `LoadWallSet`: the
    decoders read the same layout with slightly different limits and could move
    to `ModernGoldBox.Formats`. Only the decoding, not the screen code.
  - `ApplyWeaponBonuses`, `FormatItemLine`, `UseItem`, `AddInventoryItem`: the
    logic matches apart from data types and some text spacing.
  - `MinHitPoints`, `ConstitutionHitPointAdjustment`: they differ only for
    Paladins, where DKK's rule is already decided.
- **Shareable with more work:**
  - Stat recalculation: `AddReadiedItemBonus`, `RecalcCombatValues`.
  - Movement: `ClampPartyPosition`, `MoveParty`, `CheckMapCell`, `RunAreaStep`.
    CoK's side is inside `ExplorationSession`.
  - After combat: `ShowBattleResult`, `SettleBattleOutcome`,
    `ComputeBattleExperience`.
  - Temple, money and names: `RemoveCurse`, `CureBlindness`, `MoneyKindOfLine`,
    `TreasureLeft`, `MakeDosFileName`.
- **Script engine:** DKK has `ScriptMachine`; CoK has `EclVirtualMachine` and its
  services. Treat the merge as one project. Control flow, arithmetic and memory
  tables (about 18 routines) are the likely shared core. The other 22 touch game
  behavior, and some opcodes mean different things in each game.
- **Keep separate:**
  - Decided earlier: `CastCharmPerson`, `PlaceRiver`, `BuildWildernessMap`.
  - Different file formats: `SaveCharacter`, `SaveGame`, `LoadGame`,
    `LoadCharacter`, `LoadMonster`.
  - Different art and layouts: the four frame routines, `Put8x8Symbol`,
    `BuildCharacterIcon`.
- **Corrected pairings:** `DifferentSideInArea`, `ShowHeadBody`,
  `MergePictureData`, `PickSpellFromMenu`.

Merging into `Krynn.*` does not make code usable by PoR. It has to reach
`ModernGoldBox.*`, after comparing it with the PoR source.

## Not started

- **Code wheel** copy protection (`CheckCodeWheel`); decision D4 in the plan.
- **Save prompt** before changing disks (`SaveAndExit`).
- **Wall view descriptors** of the area view (`WallDesc2FromCode` to
  `WallDesc4FromCode`, `SetWallDescriptors`).

## Differences that run through many rows

These were seen in the source comments and affect more than one routine:

- Money is gold-based with seven kinds (copper to platinum, gems, jewelry);
  the Krynn games are steel-based.
- Characters carry eight class-level slots, and PoR's races, classes, level
  caps and tables differ from Krynn's.
- The script machine has its own opcode numbers (0 to 61), address map and
  character field addresses.
- Spells are levels 1 to 3, with monster and item spells numbered 57 to 67.
- Affect (effect) ids and the hook lists need their own table.
- Original saved games are not loaded (decision D6). Character and save files are
  the port's own; monster records are read by `PoolMonsterRecord`.
