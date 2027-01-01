# Shared code audit (CoK and DKK)

First written 2026-12-26 at `e375ec73`; reviewed the same day after the slices up to `92fff886`, and again at
`ae32b94b`.

## Summary

Combat, including the loop, AI, effects in a fight and combat spells, is shared, and CoK has switched to it.
Camp spells, effects on the clock and many of the rules outside combat are shared too. Still written twice: the
script virtual machine, character creation, loot collection, saving, and most menus and screens outside combat.

Owners of the 699 paired Pascal routines, from the two mapping files (approximate, see "Method and limits"):

| C# for the routine | Routines |
|---|---:|
| Both games use shared code | 215 |
| Each game has its own copy | 233 |
| Mixed: one game uses shared code, or shared code covers only part | 117 |
| No owner recorded on one side | 134 |

## Why it happens

- The former project plan's "Approach", rule 2, said "Move only what DKK needs now. Do not reorganize CoK ahead of
  a slice." DKK was therefore written beside CoK. `CLAUDE.md` says to move code down once two games need
  it, and it takes precedence.
- The "shared screens" decision (2026-12-24) covers menus, the main menu, camp and combat: screens, not
  the rules behind them.
- The character types (`Character`, `DeathKnightsCharacter`) and item records differ, so each shared rule
  needs a small interface first.

## 1. Shared code exists, but one game bypasses it

Fixed 2026-12-26. The screen changes are not yet checked by eye.

| Area | State |
|---|---|
| Damage and saving throws from CoK scripts | **Shared.** `ScriptDamageRules` runs the save and attack rolls on the effect engine and takes hit points with `HitPointDamage`; the second set of effect classes is removed |
| CoK's weight allowance | **Shared.** It uses `StrengthRules.Translated` |
| Camp spell effects | **Shared.** Both games cast camp spells through `Krynn.Core` `SpellCaster<TCreature>`; CoK's camp caster is `ChampionsCampCaster` |
| Effects running out on the clock | Both games run them through the shared effect engine and age them with `EffectAging`; CoK's host outside combat is `CampEffects` |
| Effects removed outside combat by an action | Both games use the shared effect engine, and CoK's effects added outside combat do too |
| Message window paging | One layout, `TextWindowFlow`, under `MessageWindow`, `TextWindowLayout` and `TextWindowPager` |
| Character sheet's bottom line | Both games use `ViewCharacterMenu` |
| Choosing a party member | Both games use `PartyTargetPrompt`, DKK for spell targets too |
| Game clock | Both games carry their clock with `GameClock` |
| Number entry | Both games use `BoundedNumberInput` |

## 2. Two copies, not planned

"Own copies" counts Pascal pairs whose C# owner is in each game's own projects, by Pascal unit.

| Area | Pascal units (own copies) | What is still duplicated |
|---|---|---|
| Script VM | `eclvm` 44, `eclmenu` 19 | The interpreter, its memory windows and commands (only the comparison flags are shared) |
| Camp, rest and time | `camp` 22, `gametime` 10, parts of `magic` 9 | Each game's camp host (`CampScreenSession` with `MonoGameCampMenus`, and `CampMenu`): the choices that are the game's own (save, view, icon, the map's Cast, items, town screens), and each game's side of the `RestScreen` and its Fix member adapter (`CampFixMember`, `DeathKnightsFixMember`). Shared: the routing between the camp's screens (`CampScreens`, both games since 2026-12-27); the camp, Magic, Alter (with Order, Drop, Speed and Level), Rest and save slot menus; the Cast, Memorize and Scribe, Rest and Fix, Display and Take screens; both copy protection checks; the rest time and rest step; spell storage, lists, slot, bonus, sorting and refusal rules, preparation time and timers; the rest's messages (`RestNotice`); Fix, down to its rest time |
| Items and character view | `viewchar` 16, parts of `charhlp` 13 | Sheet contents, the Spells in Memory list and the rules behind the shared screens (CoK's `CharacterViewSession`, DKK's `CampMenu`). Shared: the item list with Ready, Use, Trade, Drop, Halve, Join, Deposit, Sell and Id (`ItemsScreen`); the sheet's menu, money trade and drop, Lay on Hands and Cure (`CharacterViewScreen`); both games since 2026-12-27; item effects, sell, identify, ready checks, stacking, view menu, targeting and Lay on Hands rules |
| Creation and modification | `chargen` 11 | Creation and modification rules, the training screens (the class and hit point tables, training, level hit points and Knight promotion rules are shared) |
| Temple | `temple` 10 | Fees, the service lists and Raise Dead, which differ (the menus and cure rules are shared) |
| Loot after combat | `postcbt` 9 | Loot collection, which reads each game's own records (the verdict, restoring survivors, experience, the treasure menu's choices, the monster count and, 2026-12-27, the treasure and Take screens `ModernGoldBox.Presentation.TreasureScreen` are shared) |
| Frames | `border` 8 | Every screen border; the frames differ between the games |
| Save, load, roster | `saveload` 6 | Character files, save games and file names. Each game has its own formats, so little here can be shared (who may join the party is) |
| Exploration and 3D view | `explore` 5, `view3d` 3 | Movement, wall and backdrop drawing (the slice tables and sky colors are shared) |
| Shop | `shop` 2 | Each game's host of the shared screen and its item records (screens, prices and payment are shared) |
| Names and tables | not counted | Spell table and effect names (item name words and spell names are shared) |

The developer console executors also share 33 text strings.

## 3. Already shared

- Strength and Dexterity adjustments (`StrengthRules`, `DexterityRules`): shared.
- Giving hit points back: `ModernGoldBox.Core.Combat.HitPointRestoration`, used by the effect engine and by CoK's rest, fix, temple, regeneration, Lay on Hands and camp healing spells.
- Strength: the to-hit and damage tables, and how an effect stores a Strength (`ModernGoldBox.Core.Combat.StrengthRules`).
- Spell range arithmetic (`ModernGoldBox.Core.Magic.SpellRangeRules`); each game keeps its spell table.
- The shop's price of an item and paying for it (`ModernGoldBox.Core.Items.ShopPriceLevels`, `ShopPaymentRules`), shared by both games (SH-1 to SH-3, user 2026-12-26); CoK's stack value covers 20.
- The five-minute rest step (`ModernGoldBox.Core.Camp.RestStep`): the clock, the day's healing, spell preparation and the interruption roll.
- Camp memorizing and scribing rules (`Krynn.Core.Magic.CampSpellRules`): who may, free gift slots, moon bonus spells, list order, scribe refusals (DKK takes CoK's full messages, user 2026-12-26).
- The preparation time tally (`ModernGoldBox.Core.Magic.SpellPreparationTime`).
- The rest timers for memorizing and scribing (`ModernGoldBox.Core.Magic.SpellPreparationTimers`).
- Finishing a memorized or scribed spell (`ModernGoldBox.Core.Magic.SpellFinishing`); each game reads its own spell books
  and scrolls.
- The terrain score and feature bands of wilderness battle maps (`ModernGoldBox.Core.Combat.WildernessFeatureBands`); rivers, trees and tiles stay per game (CS-1 to CS-3).
- Gem and jewelry appraisal values (`ModernGoldBox.Core.Items.AppraisalValues`).
- Who may cast a spell (`Krynn.Core.Spells.KrynnCastingRules`, DKK's rule, MG-4).
- The theft roll for each item of a robbery (`ModernGoldBox.Core.Items.RobberyRules`).
- The script comparison flags (`ModernGoldBox.Core.Scripting.ScriptComparison`); the virtual machines themselves are still separate.
- Money (`ModernGoldBox.Core.Treasure.PartyMoneyRules`, all three games), saving throws (with the class save table and its calculation; CoK's Paladins now save as DKK's do, user 2026-12-26), class tables (with the hit point tables), names, moons, deities, Knight rules: shared.
- Training (`Krynn.Core.Characters.TrainingRules`, `LevelHitPoints`) and Knight promotion (`Krynn.Core.Knights.KnightPromotionRules`);
  experience tables and level limits come from each game (TR-1 to TR-4, user 2026-12-26).
- Class recalculation (`Krynn.Core.Characters.ClassRecalculation`): class stats, spell slots, thief skills and the progression
  table; known spells and CoK's item specials stay with each game (CC-1 to CC-18, user 2026-12-26).
- The location line (`ModernGoldBox.Presentation.LocationLine`), the saved-character roster of DKK and PoR
  (`ModernGoldBox.Formats.CharacterRoster`), size-limited file reading (`BoundedFile`) and the floor of a thief skill
  (`ModernGoldBox.Core.Characters.ThiefSkillRules`).
- Item names (`ModernGoldBox.Core.Items.ItemNameRules`, with each game's words, columns and plural types), the common
  readying messages and tests (`ReadyRules`), equipped slots (`EquippedSlots`), the carry limit
  (`CarryingRules.Capacity`) and halving a stack (`ItemStackRules.Halve`).
- What readied items do to the armor class (`ModernGoldBox.Core.Items.ArmorClassBonuses`), what a readied weapon does to
  hitting and damage (`WeaponBonusRules`; the racial bonus stays per game) and the sheet's damage text
  (`CharacterWords.Damage`). All three games are on them.
- Training readiness (`ModernGoldBox.Core.Characters.LevelTrainingRules`, with each game's class bits, experience and level
  limits; Krynn keeps its own trim of the experience) and the training screen, for all three games.
- Whether an item may be readied (`ModernGoldBox.Core.Items.ReadyRules.Check`; Krynn adds its robe-order and hoopak tests)
  and what a stack weighs (`ItemStackRules.StackWeight`), for all three games.
- What readying or unreadying an item sets off (`ModernGoldBox.Core.Items.ItemToggleRules`); the handlers stay per game.
- Who may join the party (`ModernGoldBox.Core.Characters.PartyAdditionRules`), with the Paladin and evil refusals in both games
  (not for evil NPCs, and not when importing a party; user, 2026-12-26).
- Settling a fight (`Krynn.Core.Combat.AfterCombatRules`, `AfterCombatTally`): who fled, won or lost, restoring survivors
  and the experience formulas.
- Sale price and identification (`ModernGoldBox.Core.Items.ItemServiceRules`).
- Ready-item checks (`Krynn.Core.Items.ReadyItemRules`).
- Item stacking (`ModernGoldBox.Core.Items.ItemStackRules`): halve, join, the carry limit and the removal check.
- The treasure menu after a fight (`Krynn.Core.Treasure.LootMenuRules`): its choices and the Detect Magic spell. Sharing it
  fixed DKK, which offered Detect for a spell still waiting on a rest.
- The monsters left after a fight (`Krynn.Core.Combat.AfterCombatRules.CountRemoved`).
- Temple cure rules (`Krynn.Core.Temple.TempleCureRules`): poison, petrification, who can be raised, healing amounts
  (T-1 to T-10, user 2026-12-26).
- The shop and temple menus, buying, appraising and the Heal list (`ModernGoldBox.Presentation.ShopTempleScreen`, 2026-12-27);
  both games are on it.
- Lay on Hands and the other Paladin rules (`PaladinRules`), item name words (`KrynnItemWords`), spell names
  (`KrynnSpellNames`), the 3D view's sky colors and wall slice tables (`DungeonViewTables`), Fix, rest time
  and turning undead: shared.
- Combat loop, AI, movement, attacks, manual actions, combat spells, combat view and menus: shared and used
  by both games (C9a and C10 done for CoK).
- The computer's choice of weapon and armor (`Krynn.Core.Combat.WeaponAndArmorRules`); each game describes its own items.
  Sharing it fixed CoK where its copy had drifted from a source identical to DKK's.
- Effects running out on the clock (`ModernGoldBox.Core.Characters.EffectAging`): the party walk and each effect list.
- Sound effect drivers: shared; the data tables are per game.

## Suggested order

1. The script VM. It is the largest, no longer waits for the combat switch, and some opcodes mean different
   things in the two games.
2. Frames and the 3D view, where the games differ most in what is drawn.

Merging two copies may show that they behave differently. Each such difference needs a decision before
either game changes.

## To do: standardize the maps

The area maps should look and behave the same in every game. Noted 2027-01-01; not yet planned.

- Champions of Krynn draws its area map itself (`MonoGameExploration.DrawAutomap` with `AutomapWindow`). DKK and PoR
  use `DungeonViewRenderer.DrawAreaMap`.
- Only DKK leaves open arches off the map (`DkkAreaWalls`). CoK has no list of its arches.
- Not decided: whether DKK's other walk-through scenery shows as open too (the rubble on map 50, the fences and stones
  on map 64, the hedges and trees on map 82).

## Method and limits

- `tools/pascal_routine_compare.py` paired the Pascal routines, and the two
  `pascal-routine-mapping.csv` files gave each routine's C# owner.
- The counts barely moved after the slices above, probably because the mapping's owner column was mostly not
  updated to the shared classes. The column also names types that no longer exist (roughly 30 CoK rows and
  70 DKK rows by a simple name search, some of them not real types). Treat the counts as a guide to where to
  look, not as a measure of progress. They were not recomputed in the last review.
- The reviews checked by name search that the shared classes of section 3 are used by both games, directly
  or through a shared class. The last review read the code behind the first two rows of section 1.
  The rows of section 2 come from the counts and were not each re-read in the source, so
  there may be more duplicates.
- Pascal routines that differ in text may still behave the same, and the reverse. No behavior was compared
  for this audit.
- A text similarity search over method bodies found little, because the two ports were written
  independently. It cannot be used to find duplicates here.
