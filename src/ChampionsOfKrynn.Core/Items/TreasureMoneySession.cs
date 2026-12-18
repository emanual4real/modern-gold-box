using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Items;

/// <summary>
/// The party and the one treasure-money pool that the SHOP_TEMPLE interface
/// state shares between shop and temple. Pooling, sharing and taking coins
/// act on that pool the same way in both.
/// </summary>
public abstract class TreasureMoneySession
{
    private readonly PartyMoneyService money = new();

    protected TreasureMoneySession(Party party, Money? pool)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        Pool = pool ?? Money.Empty;
    }

    public Party Party { get; }

    public Money Pool { get; protected set; }

    /// <summary>
    /// The money service, for derived services that pay from the pool.
    /// </summary>
    protected PartyMoneyService MoneyService => money;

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
