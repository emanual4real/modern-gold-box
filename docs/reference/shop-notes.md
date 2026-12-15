# Shop: scope and rules notes

Related: [pending work](../pending/shop.md).

## Scope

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

## Validation

Focused synthetic tests:

```sh
dotnet test tests/ChampionsOfKrynn.Core.Tests/ChampionsOfKrynn.Core.Tests.csproj --filter "FullyQualifiedName~ShopPricingRulesTests|FullyQualifiedName~ShopPurchaseServiceTests|FullyQualifiedName~ShopSessionTests"
```

No reference-game comparison has been performed; this slice is not **Verified**.
