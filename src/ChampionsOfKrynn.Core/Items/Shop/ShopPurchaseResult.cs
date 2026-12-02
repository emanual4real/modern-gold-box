using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Items.Shop;

public sealed record ShopPurchaseResult(
    ShopPurchaseOutcome Outcome,
    Money Pool,
    ushort? Price,
    Item? PurchasedItem);
