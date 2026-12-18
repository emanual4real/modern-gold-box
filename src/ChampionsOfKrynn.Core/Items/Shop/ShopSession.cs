using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Items.Shop;

public sealed class ShopSession
{
    private readonly ItemAppraisalService appraisal;
    private readonly ItemIdentificationService identification;
    private readonly PartyMoneyService money = new();
    private readonly ShopPurchaseService purchase;
    private readonly ItemSaleService sale;

    public ShopSession(
        Party party,
        BaseItemCatalog catalog,
        Money? pool = null,
        IRandom? random = null)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        ArgumentNullException.ThrowIfNull(catalog);
        Pool = pool ?? Money.Empty;
        var calculator =
            new CharacterInventoryCalculator(catalog);
        var inventory = new ItemInventoryService(calculator);
        purchase = new(
            inventory,
            new EquipmentRecalculationService(catalog));
        sale = new(inventory, money);
        identification = new(calculator);
        appraisal = new(random ?? new SystemRandom(), money);
    }

    public Party Party { get; }

    public Money Pool { get; private set; }

    /// <summary>
    /// money.pas:387-393 DropMoney in the SHOP_TEMPLE interface state: a
    /// character's dropped coins are added to treasureMoney, the pool.
    /// </summary>
    public void AddDroppedMoney(CoinType type, long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        Pool = Pool.With(type, checked(Pool[type] + amount));
    }

    public ShopPurchaseResult Buy(
        Character buyer,
        Item stockItem,
        byte priceLevel)
    {
        var result = purchase.Buy(
            buyer,
            stockItem,
            Pool,
            priceLevel);
        Pool = result.Pool;
        return result;
    }

    public MoneyTransferResult Sell(
        Character seller,
        Item item)
    {
        var result = sale.Sell(seller, item, Pool);
        Pool = result.Pool;
        return result;
    }

    public ItemIdentificationResult Identify(
        Character owner,
        Item item)
    {
        var result = identification.Identify(
            owner,
            item,
            Pool);
        Pool = result.Pool;
        return result;
    }

    public ushort Appraise(Item item) => sale.Quote(item);

    /// <summary>
    /// Takes one gem or jewel from the character and values it
    /// (money.pas:AppraiseMenu).
    /// </summary>
    public AppraisalOffer BeginAppraisal(
        Character owner,
        AppraisalKind kind) =>
        appraisal.BeginAppraisal(owner, kind);

    /// <summary>
    /// Sells or keeps a valued gem or jewel; steel the character cannot
    /// carry goes to the pool (money.pas:GiveSteel).
    /// </summary>
    public AppraisalResult CompleteAppraisal(
        Character owner,
        AppraisalOffer offer,
        AppraisalAction action)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var nextId = owner.Inventory.Count == 0
            ? 0
            : checked(owner.Inventory.Max(item => item.Id.Value) + 1);
        var result = appraisal.CompleteAppraisal(
            owner,
            offer,
            action,
            new(nextId),
            Pool);
        Pool = result.Pool;
        return result;
    }

    /// <summary>
    /// Replaces the pool after another service paid from it, as a temple
    /// cure does (temple.pas:ConfirmCureCost, lines 64-67), so shop and
    /// temple share the one treasure-money pool of SHOP_TEMPLE.
    /// </summary>
    public void ReplacePool(Money pool)
    {
        Pool = pool ?? throw new ArgumentNullException(nameof(pool));
    }

    public void PoolMoney()
    {
        Pool = money.Pool(Party, Pool);
    }

    public void ShareMoney()
    {
        Pool = money.Share(Party, Pool);
    }

    public MoneyTransferResult Take(
        Character character,
        CoinType type,
        long requested)
    {
        var result = money.Take(
            character,
            type,
            requested,
            Pool);
        Pool = result.Pool;
        return result;
    }
}
