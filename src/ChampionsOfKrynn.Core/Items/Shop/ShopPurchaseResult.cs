using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Items.Shop;

public sealed record ShopPurchaseResult(
    ShopPurchaseOutcome Outcome,
    Money Pool,
    int? Price,
    Item? PurchasedItem);
