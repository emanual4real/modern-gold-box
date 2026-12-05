using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Temple;

public sealed class TempleSession
{
    private readonly PartyMoneyService money = new();
    private readonly TempleService service;

    public TempleSession(
        Party party,
        IRandom random,
        Money? pool = null)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        service = new(random);
        Pool = pool ?? Money.Empty;
    }

    public Party Party { get; }

    public Money Pool { get; private set; }

    public TempleServiceResult Treat(
        Character character,
        TempleServiceKind service,
        bool acceptPayment,
        bool acceptCureWithoutCondition)
    {
        var result = this.service.Execute(
            character,
            service,
            Pool,
            acceptPayment,
            acceptCureWithoutCondition);
        Pool = result.Pool;
        return result;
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
