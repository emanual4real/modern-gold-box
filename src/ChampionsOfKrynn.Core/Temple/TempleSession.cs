using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Temple;

public sealed class TempleSession : TreasureMoneySession
{
    private readonly TempleService service;

    public TempleSession(
        Party party,
        IRandom random,
        Money? pool = null)
        : base(party, pool)
    {
        service = new(random);
    }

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
}
