using ChampionsOfKrynn.Core.Combat.Events;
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
                    ApplyPoison(session, defender, -2),
                var id when id == KnownEffectIds.SlightPoisonAttack =>
                    ApplyPoison(session, defender, 1),
                var id when id == KnownEffectIds.PoisonAttack =>
                    ApplyPoison(session, defender, 0),
                var id when id == KnownEffectIds.WeakPoisonAttack =>
                    ApplyPoison(session, defender, 4),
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

    private bool ApplyPoison(
        CombatSession session,
        CombatantState defender,
        sbyte modifier)
    {
        var poisonSaveModifier = (int)modifier;
        var resistance = defender.Character.Effects.FirstOrDefault(
            effect =>
                effect.Id == KnownEffectIds.PoisonResistance);
        if (resistance is not null)
        {
            poisonSaveModifier = modifier < 0
                ? 0
                : poisonSaveModifier + resistance.Strength;
        }

        if (savingThrows.Roll(
                defender.Character,
                0,
                poisonSaveModifier).Saved ||
            defender.Character.HasEffect(KnownEffectIds.Poisoned))
        {
            return false;
        }

        // effhndlr.pas:1421-1426: "is Poisoned" stays on the panel through
        // PauseOnly; then the poison and KillCreature(Dead, 'is killed').
        session.RecordEvent(new CombatCreatureMessageEvent(
            defender.Character.Identity.Id,
            "is Poisoned"));
        session.RecordEvent(new CombatPauseEvent());
        defender.Character.AddEffect(new(
            KnownEffectIds.Poisoned,
            0,
            1,
            0));
        session.KillCreature(defender, CreatureStatus.Dead, "is killed");
        defender.EndActions();
        return false;
    }
}
