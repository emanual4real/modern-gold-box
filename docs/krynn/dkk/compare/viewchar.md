# `viewchar.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/viewchar.pas` (1214 lines)
- DKK: `origin source/death-knights-of-krynn/src/viewchar.pas` (1403 lines)

Compared with `tools/pascal_routine_compare.py viewchar`, then by reading `ViewCharMenu`, `UseItemMenu`, `DropMoneyMenu`,
`CannotCarryItem`, `CanHeal`, `CanCure`, `PaladinLayOnHands` and `PaladinCureDisease` in both. Nothing was run. The other routines
(`DisplayChar`, `PrintMoney`, `PrintCombatStats`, `PrintStat`, `CheckItemAvail`, `ToggleItemEffect`, `ToggleReadyItem`, `ItemTradeMenu`,
`HalveItem`, `JoinItem`, `UseItem`, `SellItem`, `IdentifyItem`, `TradeTreasureMenu`, `SpellMenu`, `PickCharacter`) are 75 to 99 percent
alike and still need a line-by-line pass before code moves.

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
| VC-1 | Should CoK's Paladin get Heal (Lay on Hands) and Cure on the sheet? The CoK source has stubs, so CoK players never had them. | Yes, as DKK, Cure included as DKK's stub (asks whom, does nothing). | DKK behavior (user, 2026-12-24). Not built yet. |
| VC-2 | Deposit in a vault: CoK has no vault. | DKK's menu, with Deposit shown only in a vault. | Shared Deposit for a game with a vault (user, 2026-12-24). Not built yet. |
| VC-3 | Remember the last word on the sheet and item menus. | Yes, as DKK. | DKK behavior (user, 2026-12-24). Not built yet. |
| VC-5 | Matching items stack past the 15-item limit. | Yes, as DKK. | DKK behavior (user, 2026-12-24). Not built yet. |
| VC-7 | Keep CoK's "View Ready" (debug) and `ViewItemDetail` (V key)? DKK dropped both. | Keep them in CoK as a game override (they are CoK's features). | CoK keeps both as overrides (user, 2026-12-24). Not built yet. |
