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
}
