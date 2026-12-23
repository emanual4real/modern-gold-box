# `postcbt.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/postcbt.pas` (703 lines)
- DKK: `origin source/death-knights-of-krynn/src/postcbt.pas` (577 lines)

Findings come from reading both units and the records, constants and searches behind the points below.
Nothing was run.

## Summary

| Routine | CoK lines | DKK lines | Result | C# today (Krynn projects) |
| --- | --- | --- | --- | --- |
| `DetermineLootExp` | 47-109 | 43-95 | Same formula; three money types | `PostCombatLootCollector`, `PostCombatExperienceCalculator` (Partial) |
| `AwardExperience` | 115-144 | 103-132 | Same; DKK flags level-up | `PostCombatExperienceCalculator` |
| `DetermineCombatResults` | 153-270 | 140-232 | Same rules; other effect list | `PostCombatResolver` (Partial) |
| `PostCombatSummary` | 276-327 | 237-287 | Differs | `PostCombatScreenSession` (Partial) |
| `LootTakeItemSelection` | 334-358 | 294-319 | Same; menu handling differs | `PostCombatScreenSession` (Partial) |
| `LootTakeItemMenu` | 362-400 | 323-357 | Same | `PostCombatLootSession` (Partial) |
| `LootTakeMenu` | 406-438 | 359-398 | Same | `PostCombatScreenSession` (Partial) |
| `LootMenu` | 443-517 | 402-480 | Same commands; prompt default differs | `PostCombatScreenSession` (Partial) |
| `PostCombatCreatureCleanup` | 523-556 | 486-518 | Same | `PostCombatResolver` (Partial) |
| `PostCombat` | 641-700 | 520-575 | Differs: no NPC share; menu only with treasure | `GameLoopSession` and others (Partial) |
| `NpcTreasureShare` | 561-614 | none | CoK only | `NpcTreasureShareService` (Partial) |
| `BankPoolClone` | 617-639 | none | CoK only | `CombatSession` (Partial) |
| `PrimePostCbt` | 26-38 | none | CoK only; loads overlays | none (not needed) |

No routine exists only in DKK.

## Shared routines

### `DetermineLootExp`

Same in both: 100 per level in a duel; otherwise each defeated enemy's award plus its hit points times its
per-hit-point bonus, 2 per steel, 250 per gem, 2200 per jewel and 400 per plus on new items, divided by party
size less the members out of the fight.

The monster fields are named differently (CoK `hpRolled * xpBonusPerHp`, DKK `hpRolled * baseMaxHitPoints`,
where the names are swapped round in meaning), but the formula is the same.

CoK also pools and scores silver, copper, bronze and platinum (1 per 100, 20, 10 and 1). DKK has none of these
(see `M-1` in [money.md](money.md)).

### `AwardExperience`

The thresholds and the multi-class divisors match, including a Wisdom threshold for clerics one point lower
than the thresholds for other classes. DKK also sets `levelUpReady` from `CanLevelUp`.

### `DetermineCombatResults`

The rules for fled, won, defeated, revived and left behind are the same. Each removes a list of effects from
every member:

- Both: 3, 11, 21, 23, 27, 31, 35, 40, 52, 53
- CoK only: 51
- DKK only: 6, 13, 30, 57, 77, 107, 108, 111, 118

In DKK the added numbers include Entangled (6), Stinking Cough (30), Berserk (77), Blinded by Smoke (108) and
Fear (111). Whether the shared numbers mean the same effect in both games was not checked.

### `PostCombatSummary`

| Behavior | CoK | DKK |
| --- | --- | --- |
| Treasure found line on row 10 | None | "has found treasure" or "has found no treasure" |
| Mirror duel with no monsters | Bank withdrawal and fee message | The ordinary treasure message |
| Messages | In the unit | From `GDConsts` |

In both, a flight discards the items and pooled money and gives no experience.

### `LootMenu`

Both offer View, Take, Pool, Share, Detect and Exit under the same conditions.

| Behavior | CoK | DKK |
| --- | --- | --- |
| "Claim your treasure?" starts on | Yes (go back) | No (leave) |
| Detect search | 58 memorized slots | 74 slots, only with a spell block |
| Highlighted command between redraws | Not restored by this unit | Restored |

The four Detect Magic spell ids match.

### `PostCombat`

| Behavior | CoK | DKK |
| --- | --- | --- |
| Disarmed weapons returned first (`BankPoolClone`) | Yes | No |
| NPCs take a share of the money | Yes | No |
| Treasure menu when nothing is left | Shown | Skipped |

With the menu skipped, DKK gives no chance to view characters or share after a fight with no treasure.

## Routines only in CoK

- **`NpcTreasureShare`:** each okay NPC takes money shares equal to the low three bits of its `modified`
  field, and says "takes and hides his/her share". A search of the DKK units found no counterpart.
- **`BankPoolClone`:** gives back the weapons that disarming removed (`effhndlr.pas:1481-1488`). A search found
  no disarm list in DKK.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| PC-1 | NPC treasure share | Taken | None | |
| PC-2 | Disarmed weapons | Returned after the fight | No such list | |
| PC-3 | Treasure menu with no treasure | Shown | Skipped | |
| PC-4 | Summary treasure line | None | Found or not found | |
| PC-5 | Mirror duel message | Bank fee | Treasure | |
| PC-6 | Claim-treasure question starts on | Yes | No | |
| PC-7 | Level-up flag after experience | None | Set | |
| PC-8 | Effects cleared after combat | 11 effects | 19 effects | |

`PC-6` is the same kind of choice as `T-9` in [temple.md](temple.md). `PC-8` follows each game's effects.

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| PC-D1 | The experience divisor can be 0 when the only winners are animated (possible defect) | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |

`PC-D1` comes from reading the code: an animated member counts as a winner and also as out of the fight, so a
party with no one else left divides by zero. It was not reproduced.

## Not compared

`CharGen.RemoveCreature`, `Shop.GiveItemCopyToCreature`, `CanLevelUp`, the money menus (see
[money.md](money.md)) and the disarm effect beyond where it fills the list.
