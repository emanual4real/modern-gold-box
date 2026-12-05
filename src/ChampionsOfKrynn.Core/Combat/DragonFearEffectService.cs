using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class DragonFearEffectService
{
    private readonly SavingThrowService savingThrows;

    public DragonFearEffectService(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        savingThrows = new(random);
    }

    public IReadOnlyList<CharacterId> Apply(
        CombatSession session,
        CombatantState dragon)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dragon);
        var affected = new List<CharacterId>();
        var adjacent = session
            .GetAdjacentEnemyTargets(
                dragon.Character.Identity.Id)
            .Select(entry => entry.Target)
            .ToList();
        if (adjacent.Count == 0)
        {
            adjacent = session.Combatants
                .Where(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != dragon.Side &&
                    CombatGeometry.ChebyshevDistance(
                        dragon.Position,
                        candidate.Position) <= 1)
                .ToList();
        }

        foreach (var target in adjacent)
        {
            if (target.Character.HasEffect(
                    KnownEffectIds.GenericNoOpNinetyTwo) ||
                savingThrows.Roll(
                    target.Character,
                    4,
                    0,
                    dragon.Character).Saved)
            {
                continue;
            }

            target.Character.AddEffect(new(
                KnownEffectIds.Fear,
                0,
                0,
                1));
            target.Turned = true;
            target.Target = null;
            target.Character.Runtime.QuickFight = 1;
            if (target.Character.Identity.Npc <= 0x7f)
            {
                target.Character.Identity.SetNpc(0xb3);
            }
            affected.Add(target.Character.Identity.Id);
        }

        return affected;
    }
}
