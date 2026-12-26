using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Core;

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
        // Line 538: nobody in sight lets it go, however fast the enemies are.
        var escaped =
            session.GetEnemiesInSight(combatant.Character.Identity.Id).Count == 0 ||
            enemyMovement < creatureMovement ||
            enemyMovement == creatureMovement && random.Next(1, 2) == 1;
        if (escaped)
        {
            // cbtacts.pas:550.
            if (session.PutOutOfPlayWithStatus(
                    combatant,
                    CreatureStatus.Running,
                    // DECIDED (user, 2026-12-26): DKK's lowercase wording (DKK gdconsts.pas:1023-1095) in both games; CoK writes
                    // 'Got Away' and 'Escape is blocked' (cbtacts.pas:550-552).
                    "got away"))
            {
                combatant.Fleeing = true;
            }
        }

        else
        {
            // cbtacts.pas:552: PrintBottomLine('Escape is blocked'), in
            // order with the session's other events.
            session.RecordEvent(
                new CombatBottomLineEvent("escape is blocked"));
            combatant.EndActions();
        }
        return new(escaped, creatureMovement, enemyMovement);
    }
}
