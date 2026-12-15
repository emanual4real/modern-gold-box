# Shop: pending work

Related: [notes](../reference/shop-notes.md).

## Partially implemented

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Price scaling | `ShopPricingRules` | Partial | `shop.pas:53-99`, `131-157`; `ShopPricingRulesTests` covers all eight named levels, zero-value normalization, unknown listing fallback, explicit invalid purchase rejection, and Word multiplication wrap |
| Give item copy | `ShopPurchaseService.GiveItemCopyToCreature` | Partial | `shop.pas:100-123`; `ShopPurchaseServiceTests` covers an appended copy, carry limit, and recalculated inventory; overloaded text is not emitted |
| Buy item | `ShopPurchaseService.Buy` | Partial | `shop.pas:131-200`; tests cover character-first payment, pool fallback, no combining, overload refusal without charge, and retained stock |
| Shop screen | `ShopScreenSession` / `MonoGameShop` | Partial | `ShopMainMenu` and the buy list, reached from ECL COMBAT, with the "OverLoaded" and "Not enough Money." messages; remaining gaps are on the `shop` rows of the mapping |
| Headless shop composition | `ShopSession` | Partial | `ShopSessionTests` covers buy, identify, sell, pool, and share through one catalog-backed session/pool |

## Deferred or partial behavior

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
