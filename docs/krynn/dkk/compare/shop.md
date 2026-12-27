# `shop.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/shop.pas` (265 lines)
- DKK: `origin source/death-knights-of-krynn/src/shop.pas` (226 lines)

Findings come from reading both units and the routines, constants and callers named below. Nothing was run.

## Differences that matter most

- **Price of a stack.** DKK charges the item value times the quantity. CoK charges the value once, whatever the
  quantity.
- **Combining funds.** DKK takes all the buyer's steel and the rest from the pool. CoK pays from one or the other.
- **Joining stacks.** A bought stack joins a matching one in DKK, even when the buyer already has 16 items.
- **How shops are stocked.** DKK has a script command with eight fixed stock lists. CoK has no such command.

## Summary

| Routine | CoK lines | DKK lines | Result | C# today |
| --- | --- | --- | --- | --- |
| `ShopBuyItemSelection` (price list) | 53-98 | 42-83 | Price differs | Partial |
| `ShopBuyMenu` | 131-192 | 108-161 | Payment differs | Partial |
| `GiveItemCopyToCreature` | 100-126 | 85-103 | DKK joins stacks | Partial |
| `ShopMainMenu` | 194-262 | 163-224 | Same choices; keys and redraw differ | Partial |
| `DisplayShopMoney` | none | 24-33 | DKK only | none |
| `PrimeShop` | 36-44 | none | CoK only; loads overlays | none (not needed) |

## Shared routines

### Price

Both scale the item value by the zone's price level:

| Price level | 1 | 2 | 4 | 8 | `$10` | `$20` | `$40` | `$80` |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Price | value / 16 | value / 8 | value / 4 | value / 2 | value | value x 2 | value x 4 | value x 8 |

Both change an item value of 0 to 1 when listing it. Any other level lists the plain value.

| | CoK | DKK |
| --- | --- | --- |
| Quantity above 1 | Not used | Price times quantity |
| Smallest price | 0, for example value 1 at level 8 (free) | 1 |
| Price level storage | Word | Byte |

The sale price also treats a stack differently, in `viewchar.pas`: CoK offers half the value times the quantity over
20 (`826-846`), and DKK half the value times the quantity (`829-842`). This suggests the two games' item values for
stacks are on different scales. The item data was not checked.

### `ShopBuyMenu`: payment

| | CoK | DKK |
| --- | --- | --- |
| Buyer's money | All five coin types, counted in steel | Steel |
| Buyer can pay alone | Coins are replaced by the change in steel; gems and jewelry stay | Price subtracted from steel |
| Buyer cannot pay alone | The pool pays the whole price, if it can | Buyer's steel goes to 0 and the pool pays the rest |
| Funds on screen | Not shown in the buy list | Personal and pooled steel on rows 20 and 21 |
| List height | Rows 1-22 | Rows 1-18 |

Both check that the item can be carried before taking money, keep the item in stock after a sale, and report the same
"buys", "buys a", "Overloaded" and "not enough money" messages.

### `GiveItemCopyToCreature`

Both refuse the item when its weight would put the character more than 1,500 over the weight allowance. Both add a
copy at the end of the item list and recalculate the character.

| | CoK | DKK |
| --- | --- | --- |
| Item count limit | Refused when carrying more than 15 items | Allowed past 15 when it matches a stack already carried |
| Stacks after buying | A separate item | `JoinItem` combines matching stacks, up to 255 each |
| New item memory | `GetMem` | `GameIo.AllocSlot`, a slot in a pool of 128 items |

### `ShopMainMenu`

Both start with an empty pool, offer Buy, View, Take, Pool, Share, Appraise and Exit, show Take and Share only while
the pool holds money, and ask before leaving money behind. Escape does not answer that question in either game.

| | CoK | DKK |
| --- | --- | --- |
| Escape at the main menu | Ignored | Same as Exit |
| Leaving message | "the Shopkeeper says, ..." | "a man says, ..." |
| Interface state on leaving | Left as the shop state | Restored |
| Screen redraw | After Buy, Take, and Appraise that found something | After Buy, Take and Appraise; after Pool, see SH-D6 |

## Related: how the shop is reached and stocked

Both reach the shop from the combat script command when no monsters are loaded and the zone asks for a shop. DKK
checks for a vault first.

DKK also has script command `$3C` (`EclShop`, `eclvm.pas:1582-1620`), which opens the shop directly:

- It empties the treasure items and picks one of eight stock lists (`gdconsts.pas:15-26`). A number outside 1 to 8
  means list 1.
- Each item is copied from the item templates, identified, and put at the front of the list, so the shop shows the
  list in reverse order.

CoK's shop sells whatever items are in the treasure list at the time.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| SH-1 | Price of a stack | Value once | Value times quantity | Both: by quantity. DKK value × quantity; CoK value × quantity ÷ 20, as its items sell (user, 2026-12-26) |
| SH-2 | Smallest price | 0 | 1 | DKK for both (user, 2026-12-26) |
| SH-3 | Paying from buyer and pool together | No | Yes | DKK for both (user, 2026-12-26) |
| SH-4 | Coins used to pay | All coin types, change in steel | Steel only | |
| SH-5 | Funds shown while buying | No | Yes | DKK for both (user, 2026-12-27); built for both |
| SH-6 | Bought stacks join matching ones | No | Yes | DKK for both: VC-5 of [viewchar.md](viewchar.md), built 2026-12-26 |
| SH-7 | Buying past 16 items into a stack | No | Yes | DKK for both: VC-5 of [viewchar.md](viewchar.md), built 2026-12-26 |
| SH-8 | Escape at the shop menu | Ignored | Leaves | DKK for both (user, 2026-12-27); built |
| SH-9 | Stock command with fixed lists | No | Yes | |

Wording on the shop and temple screens: DKK's for both (user, 2026-12-27), on the shared `ShopTempleScreen`, both games.
This replaces T-10 of [temple.md](temple.md). CoK's temple shows the notice with the question, as DKK's does (user,
2026-12-27; replaces "CoK unchanged" of T-D4).

SH-4 follows from the money types ([money.pas](money.md), M-1 and M-5).

### Source defects

Fill in **Decision** with Keep or Fix. Line numbers are in `shop.pas` unless another file is named.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| SH-D1 | A price level other than the eight leaves the price unset when buying, although the list shows the value (CoK `154-163`, DKK `128-137`) | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| SH-D2 | The buyer's funds are cut to 16 bits, and so is the pool left after a purchase, so steel above 65,535 is lost (`137`, `164`, `181`, `money.pas:187`) | CoK | Keep (user, 2026-12-23); revisit with M-D1 |
| SH-D3 | Price times quantity wraps at 16 bits (`66`, `138`) | DKK | Fix (user, 2026-12-23): the price is worked out in 32 bits. Applies to CoK too since it uses DKK's price (2026-12-26) |
| SH-D4 | A stack bought by a character with no items is joined through a pointer that was never set (`93-100`) | DKK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| SH-D5 | A full item pool is not checked for (`95`, `98`) | DKK | Fix (user, 2026-12-23): a buyer with 16 items is refused (Overloaded) and keeps the money |
| SH-D6 | The redraw tied to Appraise's result is on choice 3, which is Pool (`217-220`) | DKK | Fix (user, 2026-12-23): already so; Pool does not redraw |
| SH-D7 | Joining stacks compares a stack's charges, effect and special value with themselves, so stacks that differ in effect or special value can merge (`viewchar.pas:745-746`; CoK's copy is at `743-744`) | DKK shop; the routine is in both | Keep (user, 2026-12-23) |
| SH-D8 | Stock list 8 runs 30 entries from position 40 of a 56-entry table, 13 past its end (`gdconsts.pas:16-26`) | DKK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |

SH-D4 and SH-D8 are cases where C# requires a difference: the port cannot follow an unset pointer or read past an
array.

## Implications for sharing

- The price table can be shared. Stack pricing, the smallest price and the way of paying are per-game rules.
- Item copying can be shared, with stack joining and the item limit as per-game rules.
- The stock lists and the `$3C` command belong to DKK's script support and game data.

## Not compared

- The menu routines beyond the keys that leave the menus.
- `View`, `Take`, `Pool`, `Share` and `Appraise`; see [money.pas](money.md) for the money routines.
- `CharHlp.RecalcStats` and `WeightAllowance`; [money.pas](money.md) records that the allowance matches.
- Item template data and the scripts that set price levels or call `$3C`.
