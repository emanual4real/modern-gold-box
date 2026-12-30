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

                // eclvm.pas:282-330: the loaded record keeps its lists' order, each copy of it has them reversed.
                if (copy > 0)
                {
                    character.ReverseCopiedLists();
                }

                ScaleEnemyHitPoints(character, group.DungeonLevel);
                // eclvm.pas:230-279 EclLoadMonster links the record as
                // loaded, so its hostile byte (offset 394) picks the side:
                // C_Side.PLAYER (0) fights with the party as a non-party
                // creature (combatst.pas:532-540). Any other value is
                // treated as an enemy, as CombatEffectLifecycleService does
                // for Charm.
                combatants.Add(new(
                    character,
                    character.Runtime.Hostile == 0
                        ? CombatSide.Player
                        : CombatSide.Enemy,
                    enemyPosition(encounterIndex),
                    isPartyMember: false));
                encounterIndex++;
            }
        }

        return combatants;
    }

    // eclvm.pas:258-265 EclLoadMonster: an enemy record is scaled by the difficulty. The source scales the record once
    // and copies it, so scaling each copy from the same record gives the same result.
    private static void ScaleEnemyHitPoints(
        Character character,
        ushort dungeonLevel)
    {
        if (character.Runtime.Hostile != 1)
        {
            return;
        }

        (character.CurrentHitPoints, character.MaximumHitPoints) = MonsterGroupRules.HitPoints(
            character.CurrentHitPoints, character.MaximumHitPoints, dungeonLevel);
    }
}
