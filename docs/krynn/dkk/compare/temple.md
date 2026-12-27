# `temple.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/temple.pas` (473 lines)
- DKK: `origin source/death-knights-of-krynn/src/temple.pas` (341 lines)

Findings come from reading both units and the menu, spell and effect routines they call. Nothing was run.

## The differences behind most of the others

- **DKK temples are free.** CoK quotes a price for every service and takes it from the character or the pool.
  DKK's unit has no price and no payment; a service is applied as soon as it is chosen (after the
  "cast cure anyway?" question, when that applies). It still keeps the Take, Pool, Share and Appraise commands.
- **DKK casts spells for some services.** Raise Dead and Restoration run through the spell table, so their
  rules are those of `magic.pas`. CoK implements Raise Dead in the temple unit.
- **DKK has no diseases.** Cure Disease does nothing, and Heal removes none.

## Summary

| Routine | CoK lines | DKK lines | Result | C# today |
| --- | --- | --- | --- | --- |
| `ConfirmCureAnyway` | 36-41 | 18-23 | Same; DKK's prompt for both | `ShopTempleScreen` |
| `CureBlindness` | 82-98 | 26-37 | No fee | `TempleService` |
| `CureDisease` | 102-129 | 40-42 | Empty in DKK | `TempleService` (Partial) |
| `CureWounds` | 135-185 | 47-80 | No fee; Heal removes less | `TempleService` (Partial) |
| `RaiseDead` | 193-259 | 84-113 | Differs: DKK casts the spell | `TempleService` |
| `NeutralizePoison` | 264-294 | 117-137 | No fee | `TempleService` |
| `RemoveCurse` | 298-327 | 140-160 | No fee; DKK spell misses the Cursed effect | `TempleService`, `RemoveCurseService` (Partial) |
| `StoneToFlesh` | 330-351 | 164-177 | No fee | `TempleService` |
| `HealMenu` | 355-409 | 203-276 | Eleven services; shows hit points | `ShopTempleScreen` (Partial) |
| `TempleMainMenu` | 411-470 | 278-339 | Same commands; Escape and leave prompt differ | `ShopTempleScreen` (Partial) |
| `ConfirmCureCost` | 49-79 | none | CoK only | `TempleService`, `ShopScreenSession` |
| `Restoration` | none | 181-199 | DKK only | none |
| `PrimeTemple` | 20-31 | none | CoK only; loads overlays | none (not needed) |

The C# classes are in `ChampionsOfKrynn.Core` and `ChampionsOfKrynn.Presentation`. Their status is in
[temple.md](../../cok/temple.md).

## Shared routines

### `ConfirmCureAnyway`

Both print the reason under the character's name, ask Yes/No starting on No, and clear the message window.
The prompt is `cast cure anyway: ` in CoK and `cast cure anyway? ` in DKK. DKK takes the question and every
reason from `GDConsts`, and its "cannot be raised." ends with a period.

### `CureBlindness`, `NeutralizePoison`, `StoneToFlesh`

The conditions and state changes are the same. Only the fee is gone.

- `NeutralizePoison` removes the same three effect numbers. DKK names 22 and 15 `SLOW_POISON_END` and
  `SLOW_POISON_HIT` where CoK has `SLOW_POISON` and `POISON_DAMAGE`.
- With no "is cured." message (it was part of `ConfirmCureCost`), the DKK temple unit itself reports nothing
  after these cures.

### `CureDisease`

CoK asks when the character has none of the six disease effects (31, 34, 43, 44, 50, 57), charges 500,
removes all six and recalculates Strength. DKK's routine is empty, although the menu still lists Cure
Disease. DKK's Cure Disease spell does nothing either (`magic.pas:1743-1749`).

### `CureWounds`

| Kind | Service | CoK price | Effect in both |
| --- | --- | --- | --- |
| 1 | Cure Light Wounds | 50 | Restores 1d8 |
| 2 | Cure Serious Wounds | 175 | Restores 2d8 + 1 |
| 3 | Cure Critical Wounds | 300 | Restores 3d8 + 3 |
| 4 | Heal | 2500 | Restores up to all but 1d4 hit points |

Neither game asks whether an unhurt character should be cured. Heal differs:

| Heal step | CoK | DKK |
| --- | --- | --- |
| Remove Blind | Yes | Yes |
| Remove the six disease effects | Yes | No |
| Remove Feebleminded | Yes (effect 68) | No |
| Recalculate Intelligence and Wisdom | Yes | Yes |

DKK still recalculates the two abilities that Feeblemind affects but does not remove the effect (61 in DKK).
DKK's Heal *spell* does remove it (`magic.pas:221`), so this looks like an omission in the temple.

### `RaiseDead`

Same in both: a Silvanesti or Qualinesti elf cannot be raised, and only a dead or animated character who can
be raised changes.

| Behavior | CoK | DKK (`Magic.SpellRaiseDead`, `magic.pas:2265-2284`) |
| --- | --- | --- |
| Constitution required | None; lowered only when above 0 | Base Constitution above 0, else nothing happens |
| Effects removed | Animate Dead and Poisoned | Poisoned only |
| Constitution loss | Current score | Base score, then `RecalcAbility` |
| Maximum hit points | The temple's own formula from hit points above the rolled ones | Recomputed by `RecalcAbility` from `baseMaxHitPoints` and the new bonus |
| Hit points, status | 1, okay, in play | 1, okay, in play |
| Message | "is cured." | The spell's raised message |

`RecalcAbility` can also add the regeneration effect when Constitution stays at 20 or more.

DKK passes a "Yes" to "cast cure anyway?" straight through to nothing: the spell is only cast when the
character is dead and raisable.

### `RemoveCurse`

The temple check is the same: ask when the character has no cursed item and no Cursed effect (36), then call
`Magic.SpellRemoveCurse`.

The spells differ in one number. CoK removes effect 36 first. DKK removes effect **43**
(`magic.pas:1845`), which is the Remove Curse *spell* id. DKK's effect 43 has the empty handler
(`effhndlr.pas:1883`), and no code or spell table entry adds it.

**Source defect in DKK (fixed 2026-12-23, copying CoK):** a character under Bestow Curse (effect 36) keeps it. The spell goes on to the first
cursed item, and with no cursed item it does nothing. The same applies to the cleric and mage Remove Curse
spells, which use this handler. Whether game data gives effect 43 any other way was not checked.

### `HealMenu`

| Behavior | CoK | DKK |
| --- | --- | --- |
| Services | 10, names from `templeMenuItems` | 11, spell names through `templeMenuSpells`; Restoration is last |
| Greeting | name + ", how can we help you?" | name + `howCanWeHelp`, redrawn after each service |
| Hit points | Not shown | Name and current/maximum on row 19; current is highlighted when below maximum |
| Exit command | Part of the command text | Added by `MenuVertical` |
| First highlight | Uninitialized index | First row |
| `N` key | Dereferences nil (source defect) | Ignored |

In DKK, the `#1` branch and the eleventh index (Exit) cannot be reached: the list has rows 0 to 10, and
`MenuVertical` reports the Exit command as Escape.

**Likely source defect in DKK:** `howCanWeHelp` is a `String[20]` holding `', how can we help yo'`, so the
greeting has no "u?" (`gdconsts.pas:703`).

### `TempleMainMenu`

Same in both: the pool starts empty; the menu is Heal, View, Take, Pool, Share, Appraise, Exit, with Take and
Share only while the pool holds money; Up and Down change the current character; Exit with money in the pool
shows the priest's notice and asks whether to go back for it.

| Behavior | CoK | DKK |
| --- | --- | --- |
| Menu build | One of two menu strings | One string; choices 2 and 4 left out without money |
| Escape on the main menu | Does nothing | Same as Exit |
| Priest's notice | "...a priest says..." | "...a man says...", in lower case |
| Leave question starts on | Yes (go back) | No (leave) |

In both, the second message window clears the notice before the question is read.

## `ConfirmCureCost` (CoK only)

Prints the price, asks "pay for cure", takes the fee from the character's coins (converted to steel) or else
from the pool, without combining them, and prints "is cured.". DKK's `GDConsts` still has `payForCureQuery`
and `isCuredText`; the first is never shown, and the temple uses neither.

## `Restoration` (DKK only)

Asks "has no lost levels." when no class level is below its `oldLevels` value, then casts the Restoration
spell (id 17, `magic.pas:1459-1516`) on the current character. The spell gives back **one** level, in the
lost class whose next level needs the least experience, with a share of the lost hit points. After a "Yes"
for a character with nothing lost, it restores nothing.

CoK's temple does not offer it. CoK's own Restoration spell (56) does nothing (`magic.pas:1929-1931` there), and no
CoK Pascal was found that drains a level.

## Callers

Both are reached from the script's combat opcode with no monsters loaded, through the `enterTemple` flag.
CoK primes the overlay first (`eclvm.pas:938-942`). DKK reads the flag through `enterTempleIndex` and checks
the vault and shop flags before it (`eclvm.pas:965-976`).

## Shared in C#

`Krynn.Core.Temple.TempleCureRules` (2026-12-26): the poison and petrification cures, who can be raised, and the
healing amounts. Fees, the diseases, the service lists, the raise itself and the menus stay per game.

## Implications for sharing

- A shared temple service needs per-game rules for the price (none in DKK), the service list, what Heal
  removes, and how a raise is carried out.
- `TempleService` calls its payment decision for every service, so it needs a free path for DKK.
- DKK's Raise Dead and Restoration belong with the spell rules, with the temple only choosing the target.
- Whether the DKK port keeps the effect 43 and greeting defects follows the usual `SOURCE DEFECT` rule.

## Not compared

`RollDice`, `RestoreHitPoints`, `RemoveEffect`, `RecalcAbility` (beyond Constitution), the money menus (see
[money.md](money.md)), `ViewChar` and the menu routines beyond the keys noted above.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| T-1 | Service fees | Charged | Free | Each keeps its own (user, 2026-12-26) |
| T-2 | Cure Disease | Removes six diseases | Does nothing | Each keeps its own: diseases are CoK content (2026-12-26) |
| T-3 | Heal removes diseases | Yes | No | Each keeps its own (2026-12-26) |
| T-4 | Heal removes Feebleminded | Yes | No (see T-D2) | Each keeps its own (2026-12-26; see T-D2) |
| T-5 | Restoration service | Not offered | Offered | CoK stays at ten services (user, 2026-12-26): its Restoration spell is empty and nothing there drains levels |
| T-6 | Raise Dead | Temple's own rules | Casts the spell | Each keeps its own (user, 2026-12-26) |
| T-7 | Greeting and hit points in the Heal menu | Greeting only | Also name and hit points | DKK: CoK now shows the name and hit points (user, 2026-12-26) |
| T-8 | Escape on the main menu | Does nothing | Exits | DKK: Escape exits CoK's temple too (user, 2026-12-26) |
| T-9 | Leave question starts on | Yes (go back) | No (leave) | Each keeps its own (user, 2026-12-26) |
| T-10 | Priest's notice | "a priest says" | "a man says" | Each keeps its own (user, 2026-12-26). Replaced 2026-12-27: DKK's words for both (see [shop.md](shop.md)) |

T-2 and T-3 go together: diseases either exist in a game or they do not.

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| T-D1 | Remove Curse removes effect 43, not Cursed (36); also affects the cleric and mage spells | DKK | Fix (user, 2026-12-23): copies CoK; the spell removes effect 36 |
| T-D2 | Temple Heal does not remove Feebleminded (likely defect) | DKK | Keep (user, 2026-12-23) |
| T-D3 | Greeting is cut to "how can we help yo" (likely defect) | DKK | Fix (user, 2026-12-23) |
| T-D4 | The priest's notice is cleared before it can be read | Both | Fix (user, 2026-12-23): DKK built; CoK unchanged. CoK shows the notice too since 2026-12-27 |
| T-D5 | `N` in the Heal list dereferences `nil` | CoK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| T-D6 | The first highlight in the Heal list is uninitialized | CoK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
