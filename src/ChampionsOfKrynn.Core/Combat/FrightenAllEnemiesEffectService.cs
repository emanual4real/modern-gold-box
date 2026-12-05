using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class FrightenAllEnemiesEffectService
{
    private readonly SavingThrowService savingThrows;

    public FrightenAllEnemiesEffectService(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        savingThrows = new(random);
    }

    public IReadOnlyList<CharacterId> Apply(
        CombatSession session,
        CombatantState emitter)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(emitter);
        var affected = new List<CharacterId>();
        foreach (var target in session.Combatants.Where(candidate =>
            candidate.IsInPlay &&
            candidate.Side != emitter.Side))
        {
            if (target.Character.HasEffect(
                    KnownEffectIds.GenericNoOpNinetyTwo) ||
                target.Character.HasEffect(KnownEffectIds.Fear) ||
                target.Character.HasEffect(
                    KnownEffectIds.AttackPenaltyOne))
            {
                continue;
            }

            if (target.Character.Progression.HighestLevel <= 3)
            {
                target.Character.AddEffect(new(
                    KnownEffectIds.Fear,
                    0,
                    255,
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
            else if (!savingThrows.Roll(
                    target.Character,
                    4,
                    0,
                    emitter.Character).Saved)
            {
                target.Character.AddEffect(new(
                    KnownEffectIds.AttackPenaltyOne,
                    0,
                    255,
                    1));
                affected.Add(target.Character.Identity.Id);
            }
        }

        return affected;
    }
}
