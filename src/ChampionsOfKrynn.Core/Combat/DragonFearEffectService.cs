using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class DragonFearEffectService
{
    private readonly SavingThrowService savingThrows;
    private readonly CombatAddEffectWithMessageService effectAdder;

    public DragonFearEffectService(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        savingThrows = new(random);
        effectAdder = new(random);
    }

    /// <summary>
    /// effhndlr.pas:1599-1623 EffDragonFear. The handler ignores removed.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT (effhndlr.pas:1600-1606): the source builds a range-1
    /// target list around the creature (Pathing.BuildTargetList) and
    /// compares the hostile byte of each entry from the second on. The
    /// port takes the session's adjacent opposing targets, and when it
    /// finds none, every in-play creature of another side within one cell
    /// (Chebyshev distance); it compares <see cref="CombatantState.Side"/>
    /// instead of the hostile byte.
    /// PORT DEFECT (effhndlr.pas:1613): the saving throw's caster is the
    /// dragon, not curChar, which the port does not track.
    /// Unimplemented: effhndlr.pas:1584-1592, the 'reflects the spell'
    /// message, icon flight and spellTargets rewrite when effect 71
    /// reflects the Fear (the shared condition 9 port records none).
    /// </remarks>
    public IReadOnlyList<CharacterId> Apply(
        CombatSession session,
        CombatantState dragon,
        SpellDefinition? currentSpell = null)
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

            // effhndlr.pas:1613: AddEffectWithMessage(target, 111, 0, 0, 1,
            // 1, 0, 'is terrified'): condition 9, 'is Unaffected' when it
            // stops the effect, else the message.
            // PORT DEFECT: curChar (the caster condition 9 reads and
            // reflection returns to) is not tracked; the dragon stands in.
            effectAdder.Add(
                session,
                target,
                dragon,
                KnownEffectIds.Fear,
                0,
                "is terrified",
                currentSpell?.Id,
                usingItem: false,
                strength: 0,
                onRemove: 1);
            // effhndlr.pas:1614: the state is set only when the target
            // itself holds effect 111 (a reflected effect went to curChar).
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

        return affected;
    }
}
