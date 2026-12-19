using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class FrightenAllEnemiesEffectService
{
    private readonly SavingThrowService savingThrows;
    private readonly CombatAddEffectWithMessageService effectAdder;

    public FrightenAllEnemiesEffectService(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        savingThrows = new(random);
        effectAdder = new(random);
    }

    /// <summary>
    /// effhndlr.pas:1839-1865 EffFrightenAllEnemies. The handler ignores
    /// removed.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT (effhndlr.pas:1846-1848): the source walks every
    /// creature of the party list and compares the hostile byte; the port
    /// walks the in-play combatants and compares
    /// <see cref="CombatantState.Side"/>.
    /// PORT DEFECT (effhndlr.pas:1855, 1860): curChar, the caster condition
    /// 9 reads and reflection returns to, is not tracked; the emitter
    /// stands in.
    /// Unimplemented: effhndlr.pas:1584-1592, effect 71's 'reflects the
    /// spell' message, icon flight and spellTargets rewrite (the shared
    /// condition 9 port records none).
    /// </remarks>
    public IReadOnlyList<CharacterId> Apply(
        CombatSession session,
        CombatantState emitter,
        SpellDefinition? currentSpell = null)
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
                // effhndlr.pas:1855: AddEffectWithMessage(target, 111, 0,
                // 255, 1, 1, 0, 'is terrified').
                effectAdder.Add(
                    session,
                    target,
                    emitter,
                    KnownEffectIds.Fear,
                    0,
                    "is terrified",
                    currentSpell?.Id,
                    usingItem: false,
                    strength: 255,
                    onRemove: 1);
                // effhndlr.pas:1856: only when the target holds effect 111.
                if (!target.Character.HasEffect(KnownEffectIds.Fear))
                {
                    continue;
                }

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
                // effhndlr.pas:1860: AddEffectWithMessage(target, 119, 0,
                // 255, 1, 1, 0, 'is afraid').
                effectAdder.Add(
                    session,
                    target,
                    emitter,
                    KnownEffectIds.AttackPenaltyOne,
                    0,
                    "is afraid",
                    currentSpell?.Id,
                    usingItem: false,
                    strength: 255,
                    onRemove: 1);
                if (target.Character.HasEffect(
                        KnownEffectIds.AttackPenaltyOne))
                {
                    affected.Add(target.Character.Identity.Id);
                }
            }
        }

        return affected;
    }
}
