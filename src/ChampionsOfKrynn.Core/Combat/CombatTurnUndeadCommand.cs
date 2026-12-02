using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTurnUndeadCommand
{
    private readonly IRandom random;
    private readonly ITurnUndeadTable table;

    public CombatTurnUndeadCommand(
        IRandom random,
        ITurnUndeadTable table)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.table = table ?? throw new ArgumentNullException(nameof(table));
    }

    public CombatTurnResult Execute(
        CombatSession session,
        CombatantState cleric,
        int turningLevel)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(cleric);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(turningLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(turningLevel, 13);
        if (!ReferenceEquals(session.Current, cleric) ||
            cleric.Character.Progression.ClassLevels[0] <= 0)
        {
            throw new InvalidOperationException("Only a current cleric can turn undead.");
        }

        cleric.TurnUses = unchecked((byte)(cleric.TurnUses + 1));
        var affectedLeft = random.Next(1, 12);
        var roll = random.Next(1, 20);
        var affected = 0;
        var minimumLeft = 6;
        var levelCap = 13;
        var turned = new List<CharacterId>();
        var destroyed = new List<CharacterId>();
        while (affectedLeft > 0)
        {
            var target = session.Combatants
                .Where(candidate =>
                    candidate.Side != cleric.Side &&
                    candidate.IsInPlay &&
                    !candidate.Turned &&
                    candidate.UndeadLevel > 0 &&
                    candidate.UndeadLevel <= levelCap)
                .OrderByDescending(candidate => candidate.UndeadLevel)
                .FirstOrDefault();
            if (target is null)
            {
                break;
            }

            var requirement = table.GetRequirement(target.UndeadLevel, turningLevel);
            if (roll < Math.Abs(requirement))
            {
                levelCap = Math.Max(0, target.UndeadLevel - 1);
                continue;
            }

            if (requirement > 0)
            {
                target.Character.Status = CreatureStatus.Running;
                target.Character.InPlay = false;
                target.Fleeing = true;
                target.Turned = true;
                turned.Add(target.Character.Identity.Id);
                affected++;
            }
            else
            {
                target.Character.Status = CreatureStatus.Gone;
                target.Character.InPlay = false;
                target.Turned = true;
                destroyed.Add(target.Character.Identity.Id);
                affected++;
            }

            if (minimumLeft > 0)
            {
                minimumLeft--;
            }

            affectedLeft--;
            if (affectedLeft == 0 && minimumLeft > 0 && requirement < 0)
            {
                affectedLeft++;
            }
        }

        cleric.EndActions();
        return new(
            roll,
            affected,
            turned.Count + destroyed.Count > 0,
            turned,
            destroyed);
    }
}
