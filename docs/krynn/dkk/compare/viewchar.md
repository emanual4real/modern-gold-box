# `viewchar.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/viewchar.pas` (1214 lines)
- DKK: `origin source/death-knights-of-krynn/src/viewchar.pas` (1403 lines)

Compared with `tools/pascal_routine_compare.py viewchar`, then by reading `ViewCharMenu`, `UseItemMenu`, `DropMoneyMenu`,
`CannotCarryItem`, `CanHeal`, `CanCure`, `PaladinLayOnHands` and `PaladinCureDisease` in both. Nothing was run. The other routines
(`DisplayChar`, `PrintMoney`, `PrintCombatStats`, `PrintStat`, `CheckItemAvail`, `ToggleItemEffect`, `ToggleReadyItem`, `ItemTradeMenu`,
`HalveItem`, `JoinItem`, `UseItem`, `SellItem`, `IdentifyItem`, `TradeTreasureMenu`, `SpellMenu`, `PickCharacter`) are 75 to 99 percent
alike; the line-by-line pass on them is below ("Second pass").

## Where the games differ (read so far)

| # | Routine | CoK | DKK | Newer |
| --- | --- | --- | --- | --- |
| VC-1 | `CanHeal`, `CanCure`, `PaladinLayOnHands`, `PaladinCureDisease` (CoK 1155-1191; DKK 1179-1235) | Stubs: `CanHeal` and `CanCure` return False, the procedures are empty. The sheet never offers Heal or Cure. | Real: a Paladin outside combat, status Okay, offers **Heal** (Lay on Hands: heals 2 x level, then effect 109 for 1440 minutes) and **Cure** (asks whom, applies nothing: a stub inside the real menu). | DKK |
| VC-2 | `ViewCharMenu` words (CoK 321-386; DKK 315-392) | `Items Spells Trade Drop Heal Cure Exit`, built as a string. | `Items Spells Trade Deposit Drop Heal Cure Exit`: **Deposit** replaces Drop inside a vault (`IN_VAULT`); a vault does not exist in CoK. | DKK |
| VC-3 | Menu cursor (`ViewCharMenu`, `UseItemMenu`) | Starts on the first word each time the menu is drawn again. | Remembers the last word (`savedChoice`) and opens on it after an item or spell action returns. | DKK |
| VC-4 | Escape on these menus | Escape ends the menu (`C_Keys.NONE` or `E`). | Escape (an extended key) ends the menu as Exit (`#7`, `#9`). | Same result; keys follow `menucore.md` |
| VC-5 | `CannotCarryItem` (CoK 1068-1084; DKK 1082-1110) | More than 15 items, or the weight over the allowance plus 1500, refuses the item. | A stackable item that matches one already held (same names, type, plus, bonus, curse, weight, charges below 2, effect, special) does not count against the 15-item limit. | DKK |
| VC-6 | Money types in the Drop menu and Trade | Silver, copper, bronze, platinum, steel, gems, jewelry (six listed: 1 to 6). | Steel, gems, jewelry only (4 to 6); the question says "give" in a vault. | Game data: each game keeps its own |
| VC-7 | `UseItemMenu` words | `Ready Use Trade Drop Halve Join Sell Id`, "View Ready" when the debug flag is set; `ViewItemDetail` (key V) exists. | Same words by index (`itemsMenu`, with Deposit for Drop in a vault); no `ViewItemDetail`; no "View Ready". | See decision |
| VC-8 | Hit points (`AdjustLevelHitPoints`, `HitPointCap`) | none | DKK only (1281-1401): trained levels adjust the hit points and cap them. | Game rule: stays in DKK's core |
| VC-9 | `SelectPrevNextChar` / `SelectAdjacentCharacter` | Any extended key goes to the first member. | Only Up and Down move; other extended keys change nothing. | Already decided (`menucore.md` MC-8; the pick menu uses DKK's) |

## Decisions

| # | Question | Default offered (newer) | Decision |
| --- | --- | --- | --- |
| VC-1 | Should CoK's Paladin get Heal (Lay on Hands) and Cure on the sheet? The CoK source has stubs, so CoK players never had them. | Yes, as DKK, Cure included as DKK's stub (asks whom, does nothing). | DKK behavior (user, 2026-12-24). Heal (Lay on Hands) built 2026-12-24. Cure is not offered in CoK (user, 2026-12-24: build it when the Paladin class is ported to CoK): DKK's CanCure needs `cureAbility` (DKK types.pas:145), which CoK's record does not have; DKK's Cure also does nothing (source defect kept there). |
| VC-2 | Deposit in a vault: CoK has no vault. | DKK's menu, with Deposit shown only in a vault. | Shared Deposit for a game with a vault (user, 2026-12-24). Not built yet. |
| VC-3 | Remember the last word on the sheet and item menus. | Yes, as DKK, but a new View of the sheet starts on the first word (user, 2026-12-24). | The word is kept only while the same View goes on. |
| VC-5 | Matching items stack past the 15-item limit. | Yes, as DKK. | DKK behavior (user, 2026-12-24). **Correction 2026-12-24:** DKK's `mayStack` is 1 only in the shop's purchase (DKK `shop.pas:90`); the item trade in View Character passes 0 (DKK `viewchar.pas:693`), so a trade still counts every item against the 15. The decision therefore applies to buying in the shop and is built with the shop slice, not here. |
| VC-7 | Keep CoK's "View Ready" (debug) and `ViewItemDetail` (V key)? DKK dropped both. | Keep them in CoK as a game override (they are CoK's features). | Follow DKK: neither "View Ready" nor the V key (a debug-only data dump behind `Woof` and Ctrl+D) is built or kept (user, 2026-12-24, revised). |

## Second pass (2026-12-24)

Every other routine was compared line by line after normalizing the renames. What is left is of two kinds.

**Same screen flow, a different game rule or data.** These stay in each game's core and reach the shared screen through the character
interface or a policy; none changes the screens:

| Routine | CoK | DKK |
| --- | --- | --- |
| `DisplayChar` (CoK 137-212; DKK 129-210) | Levels add `classLevels2` (the dual-class levels) and show a dual class's older levels while they are below the current dual level (`ClassCal.CurrentDualClassLevel`). The robe order name list is `orderNames`. | Levels are `classLevels` only; shows `0` when no class has a level (`found`). The robe order list is `robeOrderNames`. |
| `PrintMoney`, `TradeTreasureMenu`, `DropMoneyMenu` | Coin types 1 to 6. | Coin types 4 to 6. |
| `PrintCombatStats` (232-290; 229-283) | Armor class is `acCur[0]`; movement is worked out here (Hasted doubles, Slowed halves). THAC0 is a Byte string. | Armor class is `armorClass`; movement comes from `RecalcMovement`. THAC0 is a LongInt string. |
| `ToggleReadyItem` (613-677; 610-678) | Item 39 (robes): wrong robe order is error 4. Hoopak (`C_Item.HOOPAK`): not a Kender is error 5. Item 12 and 30 use slots 11 and 12. | Item 39: error **6, "Thief Level Too Low"** for a Thief of level 1 to 9, else 4. Item **67** (a bare number; DKK has no `HOOPAK` constant, so the item it names is not confirmed): not a Kender is error 5. Items 30 and 12 as in CoK. |
| `SellItem` (830-865; 832-864) | Stacks over 1 sell at `value div 2 * quantity div 20` because the test `(itemType <> 30) or (itemType <> 12)` is always true (a source defect); steel goes to the pool in `treasureMoney`. | `value div 2 * quantity` for any stack; the pool is `pooledMoney`. |
| `IdentifyItem` (870-911; 869-904) | Pays 100 steel from the character's coins of every type (`CoinValueInSteel`, `SetCreatureCoinsInSteel`), else from the pool. | Pays 100 steel from steel only (`coins[4]`), then the pool's steel. |
| `ToggleItemEffect` (576-611; 569-608) | Effect handler flags `overrideFlag`; ability recalc by index 0. | `handlerOverrideActive`; ability recalc by `C_Stat.STRENGTH`; effect names. Same cases. |
| `HalveItem` (703-721; 705-727) | Allocates the new stack with `GetMem`. | Allocates from the game's slot pool, or `GetMem` in combat for a non-player character. | 

None of these needs a decision for the screens. The `SellItem` stack price is a CoK **source defect** (`(a <> 30) or (a <> 12)`);
it belongs to the shop slice, which compares `money.pas` and the shop screens, and is not changed here.

**Same rules, one visible difference in the screen:**

| # | Routine | CoK | DKK | Newer |
| --- | --- | --- | --- | --- |
| VC-10 | `ItemTradeMenu` (681-698; 682-701) | The "Trade with Whom?" list starts at the last trade target (`tempCr2`), which is nil the first time. | The list starts at the last target, or the current character when there is none. | DKK |
| VC-11 | `SpellMenu` (1122-1150; 1144-1174) | Same menu. | Also sets the selected choice to the first word before building the list (`selectedChoice := 1`). | DKK (follows VC-3) |
| VC-12 | `PickCharacter` (1193-1211; 1237-1260) | Redraws the whole party list after each key. | Redraws only the highlighted row. | Already shared: `menucore.md`, the Pick Character menu. |

### Decisions (second pass)

| # | Question | Default offered | Decision |
| --- | --- | --- | --- |
| VC-10 | Trade with Whom? opens on the current character when there is no earlier target, as DKK. | DKK | DKK behavior (user, 2026-12-24). Not built yet. |
| VC-13 | `DisplayChar` and the CoK dual-class levels (`classLevels2`, `CurrentDualClassLevel`). | Drop them from the sheet. | Dual class was never completed in CoK; the shared sheet does not show it (user, 2026-12-24). The other dual-class code in CoK's core is not touched by this decision. |
| VC-14 | After "oops!" (a thief fails to read a scroll), both sources still end the turn and take the spell off the scroll when it is a combat spell (viewchar.pas:UseItem). Restore that in CoK and DKK? | Restore the source behavior. | Leave as the port is: nothing is spent (user, 2026-12-26). |

### Item screens: wording and the deal question (2026-12-27)

| # | Question | Decision |
| --- | --- | --- |
| VC-15 | Wording of the item messages: CoK 'Drop It? ', 'Is It a Deal? ', 'Sold!', 'Not Enough Money'; DKK 'Lose it? ', 'is it a deal? ', 'sold!', 'not enough money.'. | DKK wording in both games (user, 2026-12-27). Built with the shared item screen. |
| VC-16 | 'is it a deal?' highlights No in CoK (`menucore.pas:747`) and Yes in DKK (`viewchar.pas:832-905`). | DKK: Yes in both games, so Enter accepts (user, 2026-12-27). Built with the shared item screen. |

CoK uses both shared screens in every host since 2026-12-27. What else changes for a CoK player with them: a Yes/No question asks again on Escape or an arrow; the money trade list allows the viewed character and opens on the last target (VC-10); messages show on the bottom line for the game's text delay; and the Drop warning marks a magic item with `*` under Detect Magic.

### Stacking rules shared (2026-12-26)

`ModernGoldBox.Core.Items.ItemStackRules` holds Halve, Join, the carry limit and CheckItemAvail for both games.

- Join ignores weight in both games (user, 2026-12-21 for CoK, 2026-12-26 for DKK); the merged stack keeps the chosen
  item's weight and value. The "will this join a carried stack?" test of CannotCarryItem follows it.
- VC-5 is now built in CoK: a bought stack joins matching ones and may pass the 15-item limit.

### Ready-item checks shared (2026-12-26)

`Krynn.Core.Items.ReadyItemRules` decides whether an item may be readied, for both games. CoK takes DKK's rule for a
mage scroll (item 39) of the wrong order: "Thief Level Too Low" for a thief of level 1 to 9 (user, 2026-12-26). The
occupied-slot line now reads "already using ..." in CoK, as its source does. Unreadying and item effects stay per game.

### Selling and identifying shared (2026-12-26)

`ModernGoldBox.Core.Items.ItemServiceRules` holds the sale price, the identification fee and the unidentified-mask
rules. How many units of a stack a value covers stays per game (CoK 20, DKK 1). Identifying is paid as a purchase is:
the character's money first and the pool for the rest, now in CoK too (user, 2026-12-26).

### Cast and Spells need a spell ready (DKK, 2026-12-27)

Decided by the user: in DKK the combat menu offers Cast, and the character sheet offers Spells, only while a memorized
spell is ready. This replaces DKK's behavior, which also counts spells waiting to be memorized again (`combat.pas`
376-381, `viewchar.pas` 341-343; `charhlp.pas` 942-955 leaves every spell cast so marked). The spell stays queued for
the next rest. CoK is unchanged: it empties the slot when a spell is cast (`charhlp.pas` 908-920).
