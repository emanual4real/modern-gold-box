using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatEndResult(
    CombatOutcome Outcome,
    int Round,
    int PlayerSurvivors,
    int EnemySurvivors,
    IReadOnlyDictionary<CharacterId, IReadOnlyList<EffectId>> EffectsRemoved)
{
    /// <summary>
    /// Copies of thrown weapons used up during the battle
    /// (<see cref="CombatSession.ThrownTreasure"/>), in throw order.
    /// </summary>
    public IReadOnlyList<Item> ThrownTreasure { get; init; } = [];

    /// <summary>The aging deaths' messages (DKK combat.pas:123-185), shown one at a time before the battle is left.</summary>
    public IReadOnlyList<AgingPage<CombatantState>> AgingPages { get; init; } = [];

    /// <summary>
    /// The weapons postcbt.pas:617-638 BankPoolClone gave back, or failed
    /// to give back, in bank order.
    /// </summary>
    public IReadOnlyList<CombatBankReturn> BankReturns { get; init; } = [];

    /// <summary>
    /// The owner of the last banked weapon: BankPoolClone leaves
    /// GDVars.curChar on it (postcbt.pas:629), and DetermineLootExp reads
    /// it for a duel's share (postcbt.pas:57-58). Null when the bank was
    /// empty, where curChar keeps whoever it was when combat ended.
    /// </summary>
    public CharacterId? LastBankOwner =>
        BankReturns.Count > 0 ? BankReturns[^1].OwnerId : null;
}
