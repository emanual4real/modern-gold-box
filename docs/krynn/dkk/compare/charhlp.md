# `charhlp.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/charhlp.pas` (1,813 lines)
- DKK: `origin source/death-knights-of-krynn/src/charhlp.pas` (1,879 lines)

Findings come from reading both files and the callers and constants named below. Nothing was run. Drawing and menu
routines are compared only briefly.

## Differences that matter most

- **Movement** is calculated by a new DKK routine, `RecalcMovement`, which also applies haste, slow, magic boots and
  the zone's party modifier. CoK spreads this over `RecalcStats`, `CalcCreatureMovement` and effect handlers.
- **Caster level** drops CoK's "level minus 8" for Knights and Rangers casting cleric and mage spells.
- **A cast spell** is queued for memorizing again in DKK. CoK clears the slot.
- **Sweeps** get no limit in DKK: nothing sets it above zero.
- DKK adds **level-up** and **Constitution** routines that CoK keeps in `chargen.pas`, or does not have.

## Summary

| Routine | CoK lines | DKK lines | Result | C# today |
| --- | --- | --- | --- | --- |
| `TranslatedStrength`, `StrToHitAdjust`, `StrDamageAdjust`, `WeightAllowance` | 834-905 | 872-939 | Same tables | Implemented |
| `DexterityArmorAdjustment`, `DexMissileAdjust` | 796-827 | 836-865 | Same tables | Implemented |
| `WeaponAdjust` | 334-372 | 338-374 | Same | Implemented |
| `ArmorMoveAdjust`, `AddItemArmorAdjust`, `EncumbranceAdjust` | 378-455 | 380-459 | Same | Implemented |
| `RecalcStats` | 654-766 | 693-784 | Different | Partial |
| `RecalcMovement` | none | 786-809 | DKK only | none |
| `IsHelpless` | 642-652 | 683-691 | Different effect list | Implemented |
| `RemoveSpell` | 908-920 | 942-955 | Different | Implemented |
| `RemoveItem`, `AddItemCopy` | 922-963 | 957-999 | Memory handling only | Implemented |
| `InflictDamage` | 1308-1339 | 1323-1351 | Same | Partial |
| `CountTargets` | 1376-1419 | 1386-1428 | DKK can also list allies | Partial |
| `EnemyTeam`, `CountTeams`, `CalcDistance`, `EndActions`, `Guard` | 1354-1455 | 1365-1462 | Same | Implemented or Partial |
| `GetCasterLevel` | 1457-1519 | 1464-1509 | Different | Partial |
| `HasEffect`, `HasRangedWeapon`, `HasReadiedHoopak`, `HasThrowableWeapon`, `FindDamagingRangedWeapon` | various | various | Same | Implemented |
| `BandageDying` | 1660-1681 | 1635-1655 | Same | Partial |
| `DirTowardTarget` | 1743-1785 | 1720-1756 | Same | Implemented |
| `ClassSuborderIndex` | 1787-1810 | 1758-1781 | DKK adds Paladin | Implemented |
| `CanLevelUp`, `ScatterCombatIcon`, `ClassConAdj`, `PercentileRoll` | none | various | DKK only here | see below |
| Display, menu and animation routines | various | various | Mostly the same | various |

## Shared routines

### Movement: `RecalcStats` and `RecalcMovement`

Both games start from the base movement, apply the armour rule and then the encumbrance rule. Those two rules are
identical. The games differ afterwards.

| Step | CoK | DKK |
| --- | --- | --- |
| Haste and slow | Effect handlers double or halve the combat figure | `RecalcMovement` doubles or halves the movement itself |
| Magic boots (effect 9) | None. Effect 9 is a different effect | Movement doubles |
| Party modifier | Added in `CalcCreatureMovement`, before haste and slow | Added after haste, slow and boots |
| Limit | A figure below 1 or above 96 becomes 1 | No limit |
| Stored movement after `RecalcStats` | Armour and encumbrance only | Also haste, slow, boots and the party modifier |

The order changes results. With base movement 12, a party modifier of +3 and haste, CoK gives
`(12 + 3) × 2 × 2 = 60` half-steps and DKK gives `(12 × 2 + 3) × 2 = 54`.

DKK's `EffHasted` still ages the creature and doubles its attacks. The movement it doubles is overwritten by
`RecalcMovement` when the round starts (`cbtacts.pas:299`).

### Other parts of `RecalcStats`

| Part | CoK | DKK |
| --- | --- | --- |
| Coins added to encumbrance | All six slots | Slots 4 to 6, the three DKK money types |
| Melee level for sweeps (`attackLevel`) | Highest Fighter, Knight or Ranger level; otherwise 1 | Not in the source; the port calculates it (CH-D2) |

Item slots, carried weight, saving throw bonus, both armour class figures and unarmed damage are calculated the same
way.

CoK copies `attackLevel` into the sweep limit every round (`cbtacts.pas:227`). DKK has a `sweepTargets` field and
`SweepAttack` requires `attacksLeft[1] < sweepTargets`, but the only write to the field sets it to 0
(`cbtacts.pas:870`). As far as the source shows, DKK characters never sweep. Decided 2026-12-23 (CH-D2, Fix): the port sets the budget to the attack level at the start of each turn, as CoK does (Fighter, Paladin, Knight or Ranger level, else 1).

### `GetCasterLevel`

Both return 6 when the character has no Cleric or Mage level, is below Knight 9 and Ranger 8, or is using an item
(unless the spell's class is 4).

| Spell class | CoK | DKK |
| --- | --- | --- |
| Cleric | Higher of Cleric and Knight − 8, not counting earlier dual classes (removed 2026-12-23) | Higher of Cleric and Knight |
| Druid | Ranger − 7, at least 0 | Same, without dual classes |
| Mage | Higher of Mage (moon adjusted) and Ranger − 8, not counting earlier dual classes (removed 2026-12-23) | Higher of Mage (moon adjusted) and Ranger |
| Class 4 | 12 | 12 |
| Fireball with a stored fireball effect | No such rule | 15 |

A Knight of level 10 casts a cleric spell at level 2 in CoK and level 10 in DKK.

DKK Paladins of level 9 or more can cast cleric spells (`magic.pas:540`), but `GetCasterLevel` never looks at the
Paladin level. A character who is only a Paladin gets 6.

### `RemoveSpell`

| | CoK | DKK |
| --- | --- | --- |
| Slots searched | 58 | 74, in the separate spell block |
| The cast spell's slot | Cleared | Set to the spell id + `$80` |
| No spell block | Not possible | Does nothing |

`$80` marks a spell still to be memorized (`gametime.pas`, `camp.pas`). A DKK spell that has been cast is therefore
memorized again at the next rest without being chosen again. In CoK the player picks it again.

### `IsHelpless`

| | CoK | DKK |
| --- | --- | --- |
| Effect ids | 31, 51, 52, 53 | 31, 52, 53 |

### `CountTargets`

DKK takes a `sameSide` flag, so the list can hold allies instead of enemies (used at `cbtacts.pas:1859`). The effect 91
preference for the yelled-at target is the same.

### `ClassSuborderIndex`

DKK adds Paladin as index 10. In both games a class that is not listed leaves the result unset.

### Display and menu routines

| Routine | Difference |
| --- | --- |
| `DisplayCreatureName` | DKK shows a member who is ready to level up in magenta |
| `DisplayParty` | DKK also has `DisplayRoster`, which redraws only the highlighted member |
| `PrintPositionAndTime` / `PrintMiscInfo` | DKK reads the clock differently and prints the facing without CoK's zone offset |
| `SelectChar` | Different menu call and mouse handling |
| `DisplayNoncombatInterface` | DKK adds the vault screen |
| `PrintNameStringAnim` | The damage flash uses icon slot 24 in DKK and 23 in CoK |
| `CombatAnimateMovingIcon` | DKK first clamps both ends to the arena |
| `PrintItemString`, `PrintArmorClass`, `PrintHitPoints`, message windows | Same logic. Item name text was not compared |

## Routines only in DKK's unit

| Routine | What it does | CoK counterpart |
| --- | --- | --- |
| `CanLevelUp` | True when a class below level 18 and below its racial cap has the experience for the next level | No flag. Training checks experience itself, with a Kender Fighter and Ranger limit (`chargen.pas`) |
| `ClassConAdj` | Constitution hit point bonus per die | `ConHpBonus` in `chargen.pas:837`, the same table without Paladin |
| `ScatterCombatIcon` | Draws a random scatter of an area spell's icon | None found in this unit |
| `PercentileRoll` | True with the given percentage chance | Written inline where needed |

`ScatterCombatIcon` draws from the same random generator as the rules, so it changes the rolls that follow it.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| CH-1 | Order of the party modifier and haste | Modifier first, so haste doubles it | Haste first | **Decided** (user, 2026-12-24): DKK. Built 2026-12-25 (C3) |
| CH-2 | Movement limit | 1 to 96, else 1 | None | **Decided** (user, 2026-12-24): DKK (with a safe cap in C#, the stored value is a byte). Built 2026-12-25 (C3) |
| CH-3 | Magic boots | No movement effect | Movement doubles | **Decided** (user, 2026-12-24): Both: boots stay DKK content, no CoK conflict. Built 2026-12-25 (C3) |
| CH-4 | What the stored movement includes | Armour and encumbrance | Effects and party modifier too | **Decided** (user, 2026-12-24): DKK. Built 2026-12-25 (C3) |
| CH-5 | Sweeps | Limited by melee level | None happen (see CH-D2) | **Decided** (user, 2026-12-24): Both: settled by CH-D2 (sweep budget = attack level). Built 2026-12-25 (C3) |
| CH-6 | Knight casting cleric spells | Level − 8 | Level | **Decided** (user, 2026-12-24): DKK |
| CH-7 | Ranger casting mage spells | Level − 8 | Level | **Decided** (user, 2026-12-24): DKK |
| CH-8 | Dual classes in caster level | Counted | No dual classes | Both: not counted, dual classing removed (user, 2026-12-23) |
| CH-9 | Stored fireball | None | Caster level 15 | **Decided** (user, 2026-12-24): DKK |
| CH-10 | A cast spell's slot | Cleared | Queued to memorize again | Both (2026-12-21): CoK replaces clearing the slot |
| CH-11 | Effect 51 | Makes helpless | Does not | **Decided** (user, 2026-12-24): Both: effect 51 (Snake Charmed) counts as helpless in both games. Built 2026-12-25 (C4a) |
| CH-12 | Listing allies as targets | No | Yes | **Decided** (user, 2026-12-24): DKK |
| CH-13 | Level-up flag and magenta name | No | Yes | Both (2026-12-21): CoK replaces light cyan with light magenta for a creature with a level to train |

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| CH-D1 | A dual-class character whose earlier class was Fighter passes the melee test through `classLevels2`, but `attackLevel` is read only from `classLevels`, giving 0: worse than the 1 a non-fighter gets (`charhlp.pas:751-763`) | CoK | Moot: dual classing is removed (2026-12-23) |
| CH-D2 | `sweepTargets` is only ever set to 0, so sweeps cannot happen (`cbtacts.pas:620`, `870`) | DKK | Fix (user, 2026-12-23): copies CoK; the sweep budget is the attack level each turn |
| CH-D3 | The "6" test looks only at current classes, so a character whose only casting class is an earlier one gets 6, though the code below counts it (`charhlp.pas:1463-1467`) | CoK | Moot: dual classing is removed (2026-12-23) |
| CH-D4 | A character who is only a Paladin casts at level 6 whatever the Paladin level (`charhlp.pas:1472-1480`) | DKK | Fix (user, 2026-12-24, reviewed with CH-8): the Paladin level counts as a cleric caster level (a Paladin of level 9 or more casts at that level). Built 2026-12-25 (C3) |
| CH-D5 | `ClassSuborderIndex` returns an unset value for a class it does not list (`charhlp.pas:1791-1809` CoK, `1761-1780` DKK) | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CH-D6 | The Constitution bonus is unset for Constitution below 3 or above 19 (`chargen.pas:837` CoK, `charhlp.pas:1863-1876` DKK) | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CH-D7 | The missile's walk back into view can leave the view again and repeat forever (`CombatAnimateMovingIcon`); the C# port already ends it | Both | Keep (user, 2026-12-23): already ended in the port (CoK detects the repeat; DKK draws the flight as one line) |

## Port state

Done 2026-12-22: the shared rules `ModernGoldBox.Core.CarryingRules` (`ArmorMovement`, `EncumbranceMovement`,
`WeightAllowance`), which both games use. The comparison found the three routines identical, so CoK's
`MovementAdjustmentService` and `MoneyRules.WeightAllowance` now call them; the CoK tests pass unchanged. DKK's
`CharacterMovement` adds `TranslatedStrength`, `WeightAllowance` and `RecalcMovement` (`charhlp.pas:786-809`) on top. The
CoK port has two versions of the strength translation with different answers for a Strength above 25 (one throws, one
returns 0); they were left alone. DKK returns 0 there, where the source leaves the result undefined.
`RecalcMovement` reads the character's stored encumbrance; `RecalcStats` works that out and is not ported.

## Implications for sharing

- The ability score tables and the equipment rules can be shared as they are.
- Movement needs a per-game pipeline: a list of modifiers in a set order, with the limit as a game setting.
- Caster level, the helpless effect list and what happens to a cast slot fit a per-game rules object.
- `levelUpReady` adds a field to DKK's character state that the CoK port does not have.

## Not compared

- Item name text, sound ids and other data used by the display routines.
- Pixel output of the drawing and animation routines.
- DKK level-up and training beyond `CanLevelUp` and `ClassConAdj`; that is `chargen.pas` and `magic.pas`.

Done 2026-12-22: `CharacterStats.Recalculate` ports `RecalcStats` with `WeaponAdjust`, `AddItemArmorAdjust`,
`DexterityArmorAdjustment`, `StrToHitAdjust` and `StrDamageAdjust`. It returns the character with the item count,
encumbrance, hands, current damage, adjusted THAC0, armor classes, save bonus and current movement set, plus
`GDVars.equippedWeight`. The equipped slots are derived from the items, not kept (PORT DEFECT, see `EquippedSlots`).
Nothing calls it yet; `IEquipmentServices.RecalcStats` can now be built on it.
