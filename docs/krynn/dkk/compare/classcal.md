# `classcal.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/classcal.pas` (399 lines)
- DKK: `origin source/death-knights-of-krynn/src/classcal.pas` (277 lines)

Findings come from reading the two units and comparing the values of the tables they use. Nothing was run.

## Summary

| Routine | CoK lines | DKK lines | Result | C# today (`ChampionsOfKrynn.Core`) |
| --- | --- | --- | --- | --- |
| `RecalcClericSlots` | 234-256 | 193-215 | Same rules, wider slot array | `CharacterDerivedStatCalculator` |
| `RecalcSaves` | 258-305 | 217-260 | One block removed; paladin table differs | `CharacterDerivedStatCalculator` |
| `RecalcSpellSlots` | 84-170 | 41-143 | Differs | `CharacterDerivedStatCalculator` (Partial) |
| `RecalcClassStats` | 172-232 | 145-191 | Differs | `CharacterDerivedStatCalculator` |
| `RecalcThiefSkills` | 307-356 | 262-275 | Differs | `ThiefSkillCalculator` |
| `FirstEarlierClass` | 358-368 | none | CoK only | `ClassSelectionRules` |
| `FirstCurrentClass` | 370-380 | none | CoK only | `ClassSelectionRules` |
| `CurrentDualClassLevel` | 382-391 | none | CoK only | `ClassSelectionRules` |
| `EarlierClassActive` | 393-396 | none | CoK only | `CharacterProgression` |
| `PrimeClassCal` | 70-74 | none | CoK only; loads overlays | none (not needed) |

No routine exists only in DKK. The signatures of the five shared routines match apart from the record type
name (`PCharRecord` in CoK, `PCharacter` in DKK).

The four dual-class routines have no DKK counterpart, and the port no longer has them either (dual classing was removed 2026-12-23, user; docs/PLAN.md). DKK's character record has no earlier-class levels
(`classLevels2`) or `dualClassThreshold`; its `oldLevels` field holds levels from before a level drain.

## Shared routines

### `RecalcClericSlots`

Same in both: one first-level slot (two for a deity above 4), the progression for each cleric level from 2,
then the Wisdom bonus with the same six thresholds.

Differences:

- DKK does nothing when the character has no spell block (`spells = nil`).
- DKK has spell levels 1 to 7; CoK has 1 to 5.

### `RecalcSaves`

Same in both: each save starts at 20 and takes the lowest value of the character's classes. Save 0 then gets
the same Constitution adjustments, with the same race list and the same equipped item special `$86`.

Differences:

- CoK has a further block for earlier class levels (CoK 283-286). DKK has none.
- **Source defect in CoK:** that block reuses `classIndex` after the loop, so it only examines class 7.
- The paladin rows of the table differ in all 60 entries (levels 1 to 12, five saves). DKK's values are
  1 to 3 higher. The other seven classes match for levels 1 to 12.
- CoK's table has levels 1 to 12; DKK's has 1 to 18.

### `RecalcSpellSlots`

Same in both: the overall structure by class, the cleric and knight progression choice, and the robe order
choice for mages.

| Behavior | CoK | DKK |
| --- | --- | --- |
| Character without spells | Not checked | Returns at once |
| Spell levels for cleric, knight, mage | 1 to 5 (known spells: 1 to 4) | 1 to 7 for cleric and knight, 1 to 8 for mage |
| Paladin | No slots | Above level 8: progression row 10, spell levels 1 to 4 |
| Ranger above level 7: slot columns | 3 druid, 2 mage | 4 druid, 4 mage |
| Ranger above level 7: known druid spells | All of spells 1 to 100 with `castClass = 1` | Only those whose level has a slot |
| Equipped item special `$81` | Doubles mage slots of levels 1 to 3 | Not done here |

The DKK unit walks no items here (`item := items` is assigned and never used). In DKK `viewchar.pas`,
effect 1 (special `$81`) does nothing when an item is readied. I found no slot doubling elsewhere in DKK,
searching for direct writes to the mage slot row.

Progression table (`classProgression`):

- Rows 0 and 1 (cleric), 4 and 5 (knight) and 7 (mage) match for levels 2 to 8. CoK has no slots at
  levels 9 to 12 in these rows.
- Row 8 (mage, robe order other than 1) also differs below level 9:

  | Class level | CoK slots gained (spell levels 1-5) | DKK slots gained (spell levels 1-5) |
  | ---: | --- | --- |
  | 4 | 1, 1, 1, 0, 0 | 1, 1, 0, 0, 0 |
  | 5 | 1, 1, 0, 0, 0 | 1, 0, 1, 0, 0 |
  | 7 | 0, 0, 0, 1, 0 | 0, 1, 0, 1, 0 |

- DKK's rows 7 and 8 are identical, so robe order makes no difference to DKK's slot progression.
- Row 6, used by rangers, is all zero in CoK. A CoK ranger therefore gains no slots here, although it
  learns the druid spells above level 7.

### `RecalcClassStats`

Same in both: the THAC0 base from the best class, the deity bonus, the order of the three recalculations,
and unreadying equipped, uncursed items that the class mask does not allow. The THAC0 table matches for
levels 0 to 12, and the class mask table matches.

| Behavior | CoK | DKK |
| --- | --- | --- |
| Attack rate 3 (half-attacks) | Fighter or knight above 6, ranger above 7 | Also paladin above 6 |
| Attack rate 4 | Never | Fighter, knight or paladin above 12 |
| `levelHighest` | Only rises | Reset to 0 and recomputed |
| Class mask | Current classes, plus earlier classes below `levelHighest` | Current classes only |
| Earlier class levels | Count for THAC0, attacks and thief skills once active | No such concept |

In DKK the attack rate is set class by class, so a later class at level 7 to 12 overwrites a 4 set by an
earlier class above 12. It is never reset when no class qualifies, in either game.

### `RecalcThiefSkills`

Same in both: the base value for the thief level, plus the race adjustment, plus the Dexterity adjustment
for skills 1 to 5. The base table matches for levels 1 to 12, and both adjustment tables match.

| Behavior | CoK | DKK |
| --- | --- | --- |
| Level used | Current thief level, plus the earlier one once active | Current thief level |
| Race penalty larger than the base | Skill set to 0 | No check |
| Equipped item special `$8B` (effect 11) | Raises skills 1 and 2 | Not done here |
| Equipped item special `$82` (effect 2) | Level at least 4, or +10 to each skill | Not done here |

- **Possible source defect in DKK:** base plus race adjustment is negative at some levels for skill 8 of
  races 0, 4 and 5. The skill is a `Byte` and range checking is off (`/$R-`), so it would wrap to a high
  value if such a character has thief levels.
- **Source defect in CoK:** without the special `$8B` item, `skillBonus` is used without being set.
- DKK sends effect 2 to an effect handler when the item is readied (`viewchar.pas`), and has no case for
  effect 11. The handler was not examined, so whether DKK gets the same bonus another way is open.

## Implications for sharing

- `RecalcClericSlots` and `RecalcSaves` are the closest. One implementation could serve both if the tables,
  the maximum spell level and the earlier-class rule are supplied per game.
- `RecalcClassStats`, `RecalcSpellSlots` and `RecalcThiefSkills` need per-game rules as well as per-game
  tables.
- Dual classing is removed from the port (user, 2026-12-23); no CoK code ever writes `classLevels2` or `dualClassThreshold`.

## Open questions

- Where, if anywhere, DKK applies the effects of item specials `$81`, `$82` and `$8B`.
- Whether the DKK item table gives any item those specials. This needs DKK game data.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| CC-1 | Cleric and knight spell levels | 1 to 5 | 1 to 7 | Each game reads its own range from one table (CoK 5, DKK 7) |
| CC-2 | Mage spell levels | 1 to 5 | 1 to 8 | Each game reads its own range from one table (CoK 5, DKK 8) |
| CC-3 | Character without a spell block | Not checked | Returns at once | No difference in play: a CoK character always has a spell book |
| CC-4 | Paladin spell slots | None | Above level 8, spell levels 1 to 4 | DKK for both: Paladins follow DKK (user, 2026-12-26) |
| CC-5 | Ranger slot columns above level 7 | 3 druid, 2 mage | 4 druid, 4 mage | DKK's columns; CoK Rangers still gain no slots (CC-7) |
| CC-6 | Ranger known druid spells above level 7 | All druid spells | Only levels that have a slot | Kept per game |
| CC-7 | Ranger slot progression (row 6) | All zero; no slots gained | Has slot gains | Kept per game: CoK Rangers gain no slots |
| CC-8 | Mage progression, row 8 (levels 4, 5 and 7) | Differs from DKK | Same as DKK row 7 | DKK for both (user, 2026-12-26) |
| CC-9 | Paladin saving throws | CoK table | 1 to 3 higher values | DKK for both (user, 2026-12-26): CoK character creation makes no Paladins |
| CC-10 | Table level range | 1 to 12 | Saves to 18 | Kept per game: CoK gains no slots above class level 8 and refuses levels above 12 |
| CC-11 | Dual classing (saves, THAC0, attacks, class mask, thief skills) | Earlier class levels count once active | No such concept | Both: removed, no earlier class levels (user, 2026-12-23) |
| CC-12 | Paladin attack rate 3 | No | Above level 6 | DKK for both: Paladins follow DKK (user, 2026-12-26) |
| CC-13 | Attack rate 4 | Never | Fighter, knight or paladin above 12 | DKK for both; no CoK character passes level 12 |
| CC-14 | `levelHighest` | Only rises | Recomputed each time | DKK for both: recomputed (user, 2026-12-26) |
| CC-15 | Thief race penalty larger than the base | Skill set to 0 | No check | CoK for both: stored as 0 (user, 2026-12-26) |
| CC-16 | Item special `$81` | Doubles mage slots 1 to 3 | Not done in this unit | Kept: CoK only |
| CC-17 | Item special `$8B` | Raises thief skills 1 and 2 | Not done in this unit | Kept: CoK only |
| CC-18 | Item special `$82` | Thief level at least 4, or +10 to each skill | Not done in this unit | Kept: CoK only |

CC-16 to CC-18 depend on the open questions above. DKK may apply these effects elsewhere.

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| CC-D1 | Earlier-class saving throw block examines only class 7 | CoK | Moot: the earlier-class block is removed (2026-12-23) |
| CC-D2 | `skillBonus` used without being set | CoK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CC-D3 | Negative thief skill wraps to a high value (possible defect) | DKK | Fixed: stored as 0 in both games (user, 2026-12-26; replaces Keep of 2026-12-23) |

Shared since 2026-12-26: `Krynn.Core.Characters.ClassRecalculation` (THAC0, attack rate, class mask, highest level, spell slots,
thief skills) and the progression table in `KrynnClassTables`. Known spells and item specials stay with each game.
