namespace ModernGoldBox.Core.Items;

/// <summary>shop.pas:ShopBuyMenu's payment as Death Knights of Krynn has it (DKK 141-160); both games use it.</summary>
public static class ShopPaymentRules
{
    /// <summary>
    /// The buyer pays the price alone when they can; otherwise they pay all they have and the pool pays the rest. False, with
    /// nothing taken, when the two together are short.
    /// </summary>
    public static bool TryPay(int price, long buyerFunds, long pooledFunds, out long buyerLeft, out long pooledLeft)
    {
        var fromBuyer = Math.Min(price, buyerFunds);
        var fromPool = price - fromBuyer;
        var paid = fromPool <= pooledFunds;
        buyerLeft = paid ? buyerFunds - fromBuyer : buyerFunds;
        pooledLeft = paid ? pooledFunds - fromPool : pooledFunds;
        return paid;
    }
}
