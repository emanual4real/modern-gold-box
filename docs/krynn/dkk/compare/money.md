# `money.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/money.pas` (914 lines)
- DKK: `origin source/death-knights-of-krynn/src/money.pas` (596 lines)

Findings come from reading both units, the callers of their routines and the strings and types they use.
Nothing was run.

## The difference behind most of the others

CoK has seven money types (indexes 0 to 6: silver, copper, bronze, platinum, steel, gems, jewelry).
DKK keeps only **steel, gems and jewelry** (indexes 4 to 6), both on the character (`coins`) and in the pool
(`pooledMoney`). The indexes keep the same meaning in both games.

## Summary

"Same" means the same rules once the money index range is set per game.

| Routine | CoK lines | DKK lines | Result | C# today |
| --- | --- | --- | --- | --- |
| `CarryingCapacity` | 129-132 | 78-81 | Same | `MoneyRules` |
| `RemoveWeight` | 137-140 | 86-89 | Same | `PartyMoneyService` |
| `AddWeight` | 145-148 | 94-97 | Same | `PartyMoneyService` |
| `CheckOverload` | 150-165 | 99-113 | Same | `MoneyRules` |
| `GiveSteel` | 199-214 | 118-132 | Same; message text moved | `PartyMoneyService` |
| `InputNumberMax` | 216-262 | 134-181 | Same; positions come from constants | `BoundedNumberInput` (Partial) |
| `TradeMoney` | 264-276 | 183-195 | Same | `PartyMoneyService` |
| `CountPoolers` | 301-314 | 220-233 | Same | `PartyMoneyService` |
| `TakeMoney` | 401-416 | 321-335 | Same | `PartyMoneyService` |
| `PoolMoney` | 278-297 | 197-216 | Same; index range | `PartyMoneyService` |
| `ShareMoney` | 316-385 | 235-304 | Same; index range | `PartyMoneyService` |
| `DetermineTreasure` | 523-534 | 426-436 | Same; index range | `MoneyRules`, `TreasureState` |
| `DropMoney` | 387-393 | 306-313 | Differs: vault | `PartyMoneyService` |
| `ParseMoneyType` | 418-455 | 337-357 | Differs: fewer types | `MoneyTypeParser` |
| `TakeMoneyMenu` | 457-521 | 359-424 | Same flow; menu handling differs | `PartyMoneyService`, `ShopScreenSession` (Partial) |
| `AppraiseMenu` | 753-911 | 438-594 | Same rules; screen and menus differ | `ItemAppraisalService` and shop session (Partial) |
| `CoinValueInSteel` | 167-176 | none | CoK only | `MoneyRules` |
| `SetCreatureCoinsInSteel` | 178-185 | none | CoK only | `MoneyRules` |
| `SetTreasureCoinsInSteel` | 187-194 | none | CoK only | `MoneyRules` |
| `RandomBonus` | 538-547 | none | CoK only | `MoneyRules` |
| `GenerateRandomItem` | 549-751 | none | CoK only | `RandomItemGenerator` |
| `PrimeMoney` | 118-124 | none | CoK only; loads overlays | none (not needed) |

No routine exists only in DKK. `BoundedNumberInput` is in `ModernGoldBox.Presentation`; the other classes
are in `ChampionsOfKrynn.Core`.

Signatures of the shared routines match apart from type names (`PCharRecord` and `TStr40` in CoK,
`PCharacter` and `TString40` in DKK).

## Shared routines with differences

### `PoolMoney`, `ShareMoney`, `DetermineTreasure`

They loop over indexes 4 to 6 instead of 0 to 6. The pooling rule (NPC value 0 or `$B3`), the two sharing
passes and the handling of remainders are unchanged.

### `DropMoney`

Both add the dropped money to the pool in the loot screen and in shops and temples. DKK also does so in the
vault. Elsewhere the money is lost.

### `ParseMoneyType`

CoK reads G, P, B, S (then I for silver, else steel), C and J. DKK reads G, S and J and takes the type names
from `moneyNames`. In both, another letter leaves the result unset.

### `TakeMoneyMenu`

The same flow: list the pool (jewelry first), pick a type, enter an amount up to what the pool holds, repeat
until the pool is empty. DKK uses its own menu row type and menu routine, takes its prompts from `GDConsts`
and also leaves on an extended-key Escape.

### `AppraiseMenu`

Same in both:

- The gem value table and the jewelry value ranges.
- Each gem or jewel is sold for its full value in steel.
- Keeping is allowed only below 16 items and when one more unit of weight fits.
- A kept item has type 47, name id 122 (gem) or 123 (jewel), weight 1 and the rolled value.

Differences:

| Behavior | CoK | DKK |
| --- | --- | --- |
| Counts shown | "3 Gems", "1 piece of Jewelry"; a zero count is blank | A label and a number for each, zero included |
| Menus | Text menus chosen by letter | Numbered choices with unavailable ones disabled |
| Kept item memory | `GetMem` | `GameIo.AllocSlot`, a slot in a fixed item pool |

`AllocSlot` returns `nil` when the pool is full, and `AppraiseMenu` does not check for it.

## Routines only in CoK

- **`CoinValueInSteel`, `SetCreatureCoinsInSteel`, `SetTreasureCoinsInSteel`:** CoK uses these to convert
  mixed coins to steel before a payment (shop, temple, `viewchar.pas`). DKK has one currency, so its shop
  subtracts the price from `coins[4]` and then from the pool.
- **`GenerateRandomItem`, `RandomBonus`:** CoK's treasure opcode generates random items when its item id is
  `$80` or above (`eclvm.pas`). DKK's `EclTreasure` has no random branch: it copies each item from
  `GDVars.itemTemplates`, using ids listed by the script.

## Source defects

In both games:

- `TakeMoney` and the maximum passed to `InputNumberMax` use only the low 16 bits of a pool slot, which is
  a `LongInt`. The shares in `ShareMoney` are also `Word`s.
- `TakeMoney` tests for overload with the amount asked for, before cutting it to what the pool holds.
- `ShareMoney` divides by a count that includes animated characters, whom its first pass skips.
- A kept gem or jewel is lost when the character carries no items.
- `TakeMoneyMenu` increments `count` without setting it first; the value is never used.

DKK makes the first one easier to reach. Its vault loads `vaultFunds * 100` steel into the pool
(`saveload.pas:1014`), which passes 65,535 once `vaultFunds` is above 655. Whether game data ever does this
is not known.

## Implications for sharing

- Most of the unit could be one implementation that takes the set of money types as a per-game rule. The
  same applies to `TakeMoney`'s 16-bit behavior if both ports keep it.
- `DropMoney` needs to know which screens keep money in the pool.
- `ParseMoneyType` exists to read the type back from a menu row's text. The C# port could pass the type
  instead and share nothing here.
- Coin conversion and random item generation stay in `ChampionsOfKrynn.Core`.

## Not compared

`CharHlp.RecalcStats`, `FxEngine.RollDice`, `CharHlp.TranslatedStrength` and the menu routines are called
from this unit and live elsewhere. `CharHlp.WeightAllowance` was compared and matches.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| M-1 | Money types | Seven | Steel, gems, jewelry | |
| M-2 | Dropped money in the vault | No vault | Added to the pool | |
| M-3 | Appraise counts shown | Phrases; zero is blank | Label and number, zero included | DKK for both (user, 2026-12-27); CoK to follow |
| M-4 | Appraise menus | Chosen by letter | Numbered, unavailable ones disabled | DKK for both (user, 2026-12-27); CoK to follow |
| M-5 | Converting coins to steel before a payment | Done | Not needed | |
| M-6 | Random treasure items | Item id `$80` or above | No random branch | |

M-5 follows from M-1: it is needed only with more than one coin type.

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| M-D1 | `TakeMoney`, its input maximum and shares use 16 bits | Both | Fix (user, 2026-12-23) |
| M-D2 | `TakeMoney` tests overload before cutting the amount to the pool | Both | Fix (user, 2026-12-23) |
| M-D3 | `ShareMoney` divides by a count that includes animated characters | Both | Fix (user, 2026-12-23) |
| M-D4 | A kept gem or jewel is lost when the character carries no items | Both | Fix (user, 2026-12-23) |
| M-D5 | `AppraiseMenu` does not check for a full item pool | DKK | Fix (user, 2026-12-23) |

Built 2026-12-23 on the user's instruction "build the shared money rules without the defects": `Krynn.Core.Treasure.PartyMoneyRules`
holds CheckOverload, GiveSteel, Trade, Pool, Share, Drop and Take over `IMoneyHolder`; each game adapts its character. M-D1 to M-D4 are
fixed there (pool and shares are 64-bit; Take cuts the amount before the overload test; Share divides by the members paid). The second
pass of ShareMoney also no longer wraps for an over-capacity character (a Word read in the source). M-D4 (DKK) keeps the stone when the
character has no items; M-D5 is the existing `MayKeepAppraised` item-count check. Stored character coins stay 16-bit in DKK's record.
M-1 to M-6 are per-game differences the shared rule does not touch (coin types, vault drop, parse letters, appraise screens, coin
conversion, random items stay in each game).
