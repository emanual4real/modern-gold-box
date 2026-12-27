# Shop (`shop.pas`)

## Open

### Partially implemented

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Price scaling | `ShopPricingRules` | Partial | `shop.pas:53-99`, `131-157`; `ShopPricingRulesTests` covers all eight named levels, zero-value normalization, unknown listing fallback, explicit invalid purchase rejection, stack pricing and the smallest price of 1 |
| Give item copy | `ShopPurchaseService.GiveItemCopyToCreature` | Partial | `shop.pas:100-123`; `ShopPurchaseServiceTests` covers an appended copy, carry limit, and recalculated inventory; overloaded text is not emitted |
| Buy item | `ShopPurchaseService.Buy` | Partial | `shop.pas:131-200`; tests cover character-first payment, the pool paying what the character is short, overload refusal without charge, and retained stock |
| Shop screen | `ShopTempleScreen`, hosted by `ShopScreenSession` / `MonoGameShop` | Partial | `ShopMainMenu` and the buy list, reached from ECL COMBAT, with the "OverLoaded" and "Not enough Money." messages; remaining gaps are on the `shop` rows of the mapping |
| Headless shop composition | `ShopSession` | Partial | `ShopSessionTests` covers buy, identify, sell, pool, and share through one catalog-backed session/pool |

### Deferred or partial behavior

- `ShopBuyItemSelection`: **Partial**, see its mapping row.
- `PrimeShop`: DOS overlay priming has no current .NET equivalent.
- `BaseItemCatalogReader` provides bounded production/synthetic ITEMS loading
  from `ChampionsOfKrynn.Formats`; caller ownership of the user-supplied path
  remains outside this slice.
- A purchase price level outside the eight named values is not determined by
  the Pascal buy-menu branch. The C# refusal is an explicit safe boundary, not
  a verified compatibility result.

The headless prerequisite slice is complete: pricing, purchase, sale,
identification, pool/share/take, carry checks, and shared session state are
owned and tested. Remaining work is the screen gaps noted above or depends on the
broader item-effect prerequisite.

Money a character drops from the shop's View goes into the shop pool
(`ShopSession.AddDroppedMoney`). This matches `Money.DropMoney` in the
SHOP_TEMPLE interface state (`money.pas:387-393`).

## Notes

### Scope

This is the headless rule slice for
`origin source/champions-of-krynn/src/shop.pas`. It implements item pricing,
carry refusal, copying shop stock into a character inventory, recalculation,
and payment. It does not reproduce menu drawing or overlay loading.

Decided differences (user, 2026-12-26; SH-1 to SH-3 in
[shop.md](../dkk/compare/shop.md)):

- A stack costs its value times its quantity over 20, which is how it sells. The
  source charges the value once.
- Nothing costs less than 1, as in Death Knights of Krynn. The source's price can be 0.
- A buyer who is short pays all they have and the pool pays the rest, as in
  Death Knights of Krynn. In the
  source the pool then pays the whole price.

Decided 2026-12-27: the screen is the shared `ModernGoldBox.Presentation.ShopTempleScreen`, with DKK's wording, the
buyer's and the pool's steel under the goods (SH-5), Escape leaving (SH-8) and DKK's appraisal labels (M-3, M-4).

The sale price is unchanged: for a stack it is half the value times the
quantity over 20 (`viewchar.pas:836-846`).

Shop value zero is normalized to one, as the listing routine does. Listing
prices use the source's base-value fallback for unrecognized price levels.
Buying, however, has no default case for an unrecognized level and leaves its
price unset. The C# purchase service rejects such a level explicitly rather
than guessing a price.

Purchase takes from the Word-sized character balance first and takes any rest
from the pool. It checks carry capacity before copying and
only subtracts funds after the copy and recalculation succeed. A copy does not
consume the shop stock. Item IDs are made unique within the C# character
inventory, while the copied item data is retained.

Prices are worked out in 32 bits, as in Death Knights of Krynn, so a dear item
or stack no longer wraps as the source's 16-bit price does. Price listing text and the routine's temporary item-name
mutation are not ported; only the zero-value normalization is retained.

### Validation

Focused synthetic tests:

```sh
dotnet test tests/ChampionsOfKrynn.Core.Tests/ChampionsOfKrynn.Core.Tests.csproj --filter "FullyQualifiedName~ShopPricingRulesTests|FullyQualifiedName~ShopPurchaseServiceTests|FullyQualifiedName~ShopSessionTests"
```

No reference-game comparison has been performed; this slice is not **Verified**.
