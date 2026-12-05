using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatFleeCommand
{
    private readonly IRandom random;

    public CombatFleeCommand(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public CombatFleeResult Execute(
        CombatSession session,
        CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(combatant);
        if (!ReferenceEquals(session.Current, combatant))
        {
            throw new InvalidOperationException("Only the current combatant can flee.");
        }

        var enemies = session.Combatants
            .Where(candidate =>
                candidate.IsInPlay &&
                candidate.Side != combatant.Side)
            .ToArray();
        var creatureMovement = combatant.CalculateMovementRate(
            session.PartyMovementModifier) / 2;
        var enemyMovement = enemies.Length == 0
            ? 0
            : enemies.Max(enemy =>
                enemy.CalculateMovementRate(session.PartyMovementModifier) / 2);
        var escaped = enemies.Length == 0 ||
            enemyMovement < creatureMovement ||
            enemyMovement == creatureMovement && random.Next(1, 2) == 1;
        if (escaped)
        {
            if (session.PutOutOfPlayWithStatus(
                    combatant,
                    CreatureStatus.Running))
            {
                combatant.Fleeing = true;
            }
        }

        else
        {
            combatant.EndActions();
        }
        return new(escaped, creatureMovement, enemyMovement);
    }
}
