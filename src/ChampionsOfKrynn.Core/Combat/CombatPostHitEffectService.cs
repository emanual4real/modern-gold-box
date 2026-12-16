using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatPostHitEffectService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;

    public CombatPostHitEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
    }

    public bool Apply(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        byte condition)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        if (condition is not 2 and not 3)
        {
            throw new ArgumentOutOfRangeException(nameof(condition));
        }

        var targetParalyzed = false;
        foreach (var effectId in
                 CombatEffectConditionService.GetEffectIds(condition))
        {
            if (!attacker.Character.HasEffect(effectId))
            {
                continue;
            }

            targetParalyzed |= effectId switch
            {
                var id when id == KnownEffectIds.GhoulParalysis =>
                    ApplyGhoulParalysis(defender),
                var id when
                    id == KnownEffectIds.ParalyzingHit ||
                    id == KnownEffectIds.ParalyzingStrike =>
                    TryParalyzeTarget(defender),
                var id when id == KnownEffectIds.StrongPoisonAttack =>
                    ApplyPoison(session, attacker, defender, -2),
                var id when id == KnownEffectIds.SlightPoisonAttack =>
                    ApplyPoison(session, attacker, defender, 1),
                var id when id == KnownEffectIds.PoisonAttack =>
                    ApplyPoison(session, attacker, defender, 0),
                var id when id == KnownEffectIds.WeakPoisonAttack =>
                    ApplyPoison(session, attacker, defender, 4),
                _ => false,
            };
        }

        return targetParalyzed;
    }

    private bool ApplyGhoulParalysis(CombatantState defender) =>
        defender.Character.Identity.Race > Race.QualinestiElf &&
        TryParalyzeTarget(defender);

    private bool TryParalyzeTarget(CombatantState defender)
    {
        if (defender.Character.HasEffect(KnownEffectIds.ImmuneParalysis) ||
            defender.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison) ||
            savingThrows.Roll(defender.Character, 0).Saved)
        {
            return false;
        }

        defender.Character.AddEffect(new(
            KnownEffectIds.Paralyzed,
            100,
            12,
            0));
        defender.EndActions();
        return true;
    }

    /// <summary>
    /// effhndlr.pas:1430-1437, 1870-1878: the poison attack effects call
    /// PoisonTarget (effhndlr.pas:1412-1428) with their save modifier.
    /// MakeAttack has set the attacker's combat target to the defender
    /// (cbtacts.pas:913) and curChar to the attacker (cbtacts.pas:922-923).
    /// </summary>
    /// <returns>
    /// False: poison does not paralyze, so it never sets TargetParalyzed.
    /// </returns>
    private bool ApplyPoison(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        sbyte modifier)
    {
        CombatPoisonTarget.Apply(
            session,
            savingThrows,
            attacker,
            defender,
            modifier);
        return false;
    }
}
