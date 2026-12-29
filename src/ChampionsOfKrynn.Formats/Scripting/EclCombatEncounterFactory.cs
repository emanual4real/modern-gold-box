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

    // eclvm.pas:258-265 EclLoadMonster: an enemy record loaded on dungeon
    // level 1..5 has its current and maximum hit points scaled by
    // (dungeonLevel + 1) div 4; if either becomes 0, both become 1. The
    // source scales the record once and copies it, so scaling each copy
    // from the same record gives the same result.
    private static void ScaleEnemyHitPoints(
        Character character,
        ushort dungeonLevel)
    {
        if (character.Runtime.Hostile != 1 ||
            dungeonLevel is 0 or >= 6)
        {
            return;
        }

        // SOURCE DEFECT: eclvm.pas:259-260 stores the Word product back in
        // the Byte hpCur/hpMax, so on level 5 a record with more than 170
        // hit points wraps (255 becomes 382, stored as 126). Kept.
        character.CurrentHitPoints = unchecked((byte)(
            character.CurrentHitPoints * (dungeonLevel + 1) / 4));
        character.MaximumHitPoints = unchecked((byte)(
            character.MaximumHitPoints * (dungeonLevel + 1) / 4));
        if (character.CurrentHitPoints == 0 ||
            character.MaximumHitPoints == 0)
        {
            character.CurrentHitPoints = 1;
            character.MaximumHitPoints = 1;
        }
    }
}
