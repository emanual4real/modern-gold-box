# Shared code audit (CoK and DKK)

2026-12-26, branch `dkk-port` at `e375ec73`. The routine counts are from before the fixes in section 1.

## Summary

Combat, effects and combat spells are mostly shared, and CoK's switch to them is planned
([shared-combat-plan.md](./shared-combat-plan.md), C9a and C10). Most rules outside combat are written
twice, and no plan found in `docs/PLAN.md` covers them.

Of 699 Pascal routines that pair up between the two games:

| C# for the routine | Routines |
|---|---:|
| Both games use shared code | 216 |
| Each game has its own copy | 231 |
| Mixed: one game uses shared code, or shared code covers only part | 118 |
| No owner recorded on one side | 134 |

## Why it happens

- `docs/PLAN.md`, "Approach", rule 2 says "Move only what DKK needs now. Do not reorganize CoK ahead of
  a slice." DKK was therefore written beside CoK. `CLAUDE.md` says to move code down once two games need
  it, and it takes precedence.
- The "shared screens" decision (2026-12-24) covers menus, the main menu, camp and combat: screens, not
  the rules behind them.
- The character types (`Character`, `DeathKnightsCharacter`) and item records differ, so each shared rule
  needs a small interface first.

## 1. Shared code exists, but one game bypasses it

Fixed 2026-12-26, except camp spells. Not yet checked by eye.

| Area | State |
|---|---|
| Camp spell effects | **Open.** CoK has its own `CampSpellHandlerDispatcher` (about 1,100 lines); DKK casts through `Krynn.Core` `SpellCaster<TCreature>` |
| Message window paging | One layout, `TextWindowFlow`, under `MessageWindow`, `TextWindowLayout` and `TextWindowPager` |
| Character sheet's bottom line | Both games use `ViewCharacterMenu` |
| Choosing a party member | Both games use `PartyTargetPrompt`, DKK for spell targets too |
| Game clock | Both games carry their clock with `GameClock` |
| Number entry | Both games use `BoundedNumberInput` |

## 2. Two copies, not planned

Line counts are whole files and approximate. "Routines" counts Pascal pairs with a C# owner in each
game's own projects.

| Area | Routines | CoK lines | DKK lines | What is duplicated |
|---|---:|---:|---:|---|
| Script VM (`eclvm`, `eclmenu`) | 66 | 6,000 | 2,600 | The interpreter, its memory windows and commands |
| Camp, rest and time rules | 35 | 3,700 (includes the camp spells above) | 1,600 | Memorize, scribe, spell slots, rest, healing over time |
| Creation, modification, training | 11 | 2,000 | 1,600 | Rules and tables: hit dice, hit die sides, fixed hit point levels are identical |
| Items and character view | 18 | not sized | not sized | Halve, join, trade, ready, lay on hands, sheet contents |
| Class recalculation (`classcal`) | 5 | 670 | 530 | Thief skills, spell slots, class stats (saves are now shared; thief skills differ by CoK's item effects) |
| Exploration and 3D view | 12 | not sized | not sized | Movement, wall and backdrop drawing (the slice tables and sky colors are shared since 2026-12-26) |
| Temple and shop | 14 | 730 | 390 | Every cure, pricing, buying |
| Frames (`border`) | 8 | 550 | 230 | Every screen border |
| Loot after combat | 9 | not sized | not sized | Experience, take and share menus |
| Save, load, roster | 6 | not sized | not sized | Character files; the name checks have the same error texts |
| Names and tables | n/a | 170+ | 330 | Spell table, effect names (item name words and spell names are shared since 2026-12-26) |

The developer console executors also share 33 text strings.

## 3. Already shared or scheduled

- Strength and Dexterity adjustments (`StrengthRules`, `DexterityRules`): shared.
- Giving hit points back: `ModernGoldBox.Core.Combat.HitPointRestoration`, used by the effect engine and by CoK's rest, fix, temple, regeneration and Lay on Hands. CoK's camp healing spells (`CampSpellHandlerDispatcher`) still have their own copy.
- Strength: the to-hit and damage tables, and how an effect stores a Strength (`ModernGoldBox.Core.Combat.StrengthRules`).
- Spell range arithmetic (`ModernGoldBox.Core.Magic.SpellRangeRules`); each game keeps its spell table.
- The shop's price of an item and paying for it (`ModernGoldBox.Core.Items.ShopPriceLevels`, `ShopPaymentRules`), shared by both games (SH-1 to SH-3, user 2026-12-26); CoK's stack value covers 20.
- The preparation time tally (`ModernGoldBox.Core.Magic.SpellPreparationTime`).
- The rest timers for memorizing and scribing (`ModernGoldBox.Core.Magic.SpellPreparationTimers`); finishing a spell stays per game, since the spell books and scrolls differ.
- The terrain score and feature bands of wilderness battle maps (`ModernGoldBox.Core.Combat.WildernessFeatureBands`); rivers, trees and tiles stay per game (CS-1 to CS-3).
- Gem and jewelry appraisal values (`ModernGoldBox.Core.Items.AppraisalValues`).
- Who may cast a spell (`Krynn.Core.Spells.KrynnCastingRules`, DKK's rule, MG-4).
- The theft roll for each item of a robbery (`ModernGoldBox.Core.Items.RobberyRules`).
- Money (`PartyMoneyRules`), saving throws (with the class save table and its calculation; CoK's Paladins now save as DKK's do, user 2026-12-26), class tables (with the hit point tables), names, moons, deities, Knight rules: shared.
- Combat loop, AI, movement, attacks, manual actions, combat view and menus: shared, used by DKK. CoK
  switches in C9a and C10, which also retires most of its own effect handlers.
- Sound effect drivers: shared; the data tables are per game.

## Suggested order

1. Names and tables, then class recalculation and creation/training.
2. Camp and time rules with camp spells, then temple and shop.
3. Frames and the 3D view.
4. The script VM, after the combat switch. It is the largest, and some opcodes mean different things in
   the two games.

Merging two copies may show that they behave differently. Each such difference needs a decision before
either game changes.

## Method and limits

- `tools/pascal_routine_compare.py` paired the Pascal routines, and the two
  `pascal-routine-mapping.csv` files gave each routine's C# owner.
- The mapping can overstate duplication: an owner listed in a game project may only wrap shared code
  (CoK money does). Section 1 and the main rows of section 2 were spot-checked in the source; not every
  routine was.
- Pascal routines that differ in text may still behave the same, and the reverse. No behavior was compared
  for this audit.
- A text similarity search over method bodies found little, because the two ports were written
  independently. It cannot be used to find duplicates here.
