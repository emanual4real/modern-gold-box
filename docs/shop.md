# Shop (`shop.pas`)

## Open

### Partially implemented

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Price scaling | `ShopPricingRules` | Partial | `shop.pas:53-99`, `131-157`; `ShopPricingRulesTests` covers all eight named levels, zero-value normalization, unknown listing fallback, explicit invalid purchase rejection, and Word multiplication wrap |
| Give item copy | `ShopPurchaseService.GiveItemCopyToCreature` | Partial | `shop.pas:100-123`; `ShopPurchaseServiceTests` covers an appended copy, carry limit, and recalculated inventory; overloaded text is not emitted |
| Buy item | `ShopPurchaseService.Buy` | Partial | `shop.pas:131-200`; tests cover character-first payment, pool fallback, no combining, overload refusal without charge, and retained stock |
| Shop screen | `ShopScreenSession` / `MonoGameShop` | Partial | `ShopMainMenu` and the buy list, reached from ECL COMBAT, with the "OverLoaded" and "Not enough Money." messages; remaining gaps are on the `shop` rows of the mapping |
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

Shop value zero is normalized to one, as the listing routine does. Listing
prices use the source's base-value fallback for unrecognized price levels.
Buying, however, has no default case for an unrecognized level and leaves its
price unset. The C# purchase service rejects such a level explicitly rather
than guessing a price.

Purchase checks the Word-sized character balance first, then the full pool
balance; it never combines them. It checks carry capacity before copying and
only subtracts funds after the copy and recalculation succeed. A copy does not
consume the shop stock. Item IDs are made unique within the C# character
inventory, while the copied item data is retained.

Price multiplication is stored as a Pascal `Word`; the C# pricing rule
preserves 16-bit wrap. Price listing text and the routine's temporary item-name
mutation are not ported; only the zero-value normalization is retained.

### Validation

Focused synthetic tests:

```sh
dotnet test tests/ChampionsOfKrynn.Core.Tests/ChampionsOfKrynn.Core.Tests.csproj --filter "FullyQualifiedName~ShopPricingRulesTests|FullyQualifiedName~ShopPurchaseServiceTests|FullyQualifiedName~ShopSessionTests"
```

No reference-game comparison has been performed; this slice is not **Verified**.
