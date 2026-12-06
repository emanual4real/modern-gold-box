using ChampionsOfKrynn.Core.Characters;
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
        var identityOffset = combatants.Count;
        var encounterIndex = 0;
        foreach (var group in encounter.Monsters)
        {
            for (var copy = 0; copy < group.Count; copy++)
            {
                Character? character = null;
                var catalogIndex =
                    identityOffset + encounterIndex;
                for (var attempt = 0;
                     attempt <= combatants.Count;
                     attempt++)
                {
                    var candidate = catalog.Create(
                        group.CreatureId,
                        catalogIndex + attempt) ??
                        throw new InvalidOperationException(
                            $"ECL creature catalog {group.CreatureId} returned no character.");
                    if (combatants.All(existing =>
                        existing.Character.Identity.Id !=
                        candidate.Identity.Id))
                    {
                        character = candidate;
                        break;
                    }
                }
                if (character is null)
                {
                    throw new InvalidOperationException(
                        $"ECL creature catalog {group.CreatureId} could not produce a unique character identity.");
                }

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
