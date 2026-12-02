using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatFleeCommand
{
    private readonly IRandom random;
    private readonly EffectModifierService effectModifiers = new();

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
        var creatureMovement = CalculateMovement(combatant);
        var enemyMovement = enemies.Length == 0
            ? 0
            : enemies.Max(CalculateMovement);
        var escaped = enemies.Length == 0 ||
            enemyMovement < creatureMovement ||
            enemyMovement == creatureMovement && random.Next(1, 2) == 1;
        if (escaped)
        {
            combatant.Character.Status = CreatureStatus.Running;
            combatant.Character.InPlay = false;
            combatant.Fleeing = true;
        }

        combatant.EndActions();
        return new(escaped, creatureMovement, enemyMovement);
    }

    private int CalculateMovement(CombatantState combatant)
    {
        var movement = combatant.Character.Runtime.CurrentMovement == 0
            ? combatant.Character.Progression.MovementBase
            : combatant.Character.Runtime.CurrentMovement;
        if (movement is < 1 or > 96)
        {
            movement = 1;
        }

        var halfSteps = Math.Min(
            byte.MaxValue,
            effectModifiers.ModifyRate(
                combatant.Character,
                movement * 2,
                EffectModifierKind.MovementRate));
        return halfSteps / 2;
    }
}
