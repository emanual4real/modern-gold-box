using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Temple;

public sealed record TempleServiceResult(
    TempleServiceOutcome Outcome,
    Money Pool,
    long CostInSteel,
    bool PaidFromPool,
    int HealingAmount);
