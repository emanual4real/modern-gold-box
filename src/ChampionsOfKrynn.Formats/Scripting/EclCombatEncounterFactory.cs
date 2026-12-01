using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclCombatEncounterFactory
{
    private readonly IEclCreatureCatalog catalog;

    public EclCombatEncounterFactory(IEclCreatureCatalog catalog)
    {
        this.catalog = catalog ??
            throw new ArgumentNullException(nameof(catalog));
    }

    public IReadOnlyList<CombatantState> CreateCombatants(
        EclEncounterState encounter,
        IEnumerable<CombatantState> party,
        Func<int, CombatPosition> enemyPosition)
    {
        ArgumentNullException.ThrowIfNull(encounter);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(enemyPosition);
        var combatants = party.ToList();
        var encounterIndex = 0;
        foreach (var group in encounter.Monsters)
        {
            for (var copy = 0; copy < group.Count; copy++)
            {
                var character = catalog.Create(
                    group.CreatureId,
                    encounterIndex) ??
                    throw new InvalidOperationException(
                        $"ECL creature catalog {group.CreatureId} returned no character.");
                combatants.Add(new(
                    character,
                    CombatSide.Enemy,
                    enemyPosition(encounterIndex),
                    isPartyMember: false));
                encounterIndex++;
            }
        }

        return combatants;
    }
}
