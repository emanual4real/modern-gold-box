using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellCommand
{
    private readonly CombatSpellCatalog catalog;

    public CombatSpellCommand(CombatSpellCatalog catalog)
    {
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    public CombatSpellCastOutcome Begin(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        if (!ReferenceEquals(session.Current, caster))
        {
            throw new InvalidOperationException("Only the current combatant can cast.");
        }

        if (!CombatActionPolicy.CanCast(caster))
        {
            throw new InvalidOperationException("The combatant cannot cast right now.");
        }

        var policy = SpellActivityPolicy.Check(caster.Character, SpellActivity.Cast);
        if (!policy.Allowed)
        {
            throw new InvalidOperationException(policy.FailureReason);
        }

        if (!caster.Character.Spells.Memorized.Any(slot =>
                slot is { Pending: false } && slot.Spell == spell))
        {
            throw new InvalidOperationException("That spell is not currently memorized.");
        }

        var profile = catalog.Get(spell);
        if (!profile.CombatAllowed)
        {
            throw new InvalidOperationException("That is a camp-only spell.");
        }

        var line = session.WalkLine(
            caster.Character.Identity.Id,
            target.Position,
            profile.Range);
        if (!line.Reached)
        {
            throw new InvalidOperationException("The spell target is out of range or line of sight.");
        }

        if (!session.CanTarget(
                caster.Character.Identity.Id,
                target.Character.Identity.Id,
                allowSameSide: true))
        {
            throw new InvalidOperationException("The spell target is unavailable.");
        }

        if (profile.InitiativeDelay == 0)
        {
            ConsumeSpell(caster.Character, spell);
            caster.QueuedSpell = null;
            caster.Initiative = 0;
            caster.Movement = 0;
            return new(
                spell,
                caster.Character.Identity.Id,
                target.Character.Identity.Id,
                false,
                true);
        }

        caster.QueuedSpell = spell;
        caster.Target = target.Character.Identity.Id;
        caster.Initiative = Math.Max(1, caster.Initiative - profile.InitiativeDelay);
        session.ReorderCurrentAfterCastDelay();
        return new(
            spell,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            true,
            false);
    }

    public CombatSpellCastOutcome Complete(
        CombatSession session,
        CombatantState caster)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        if (!ReferenceEquals(session.Current, caster) ||
            caster.QueuedSpell is not { } spell ||
            caster.Target is not { } target)
        {
            throw new InvalidOperationException("The combatant has no pending spell to complete.");
        }

        ConsumeSpell(caster.Character, spell);
        caster.QueuedSpell = null;
        caster.Initiative = 0;
        caster.Movement = 0;
        return new(
            spell,
            caster.Character.Identity.Id,
            target,
            true,
            true);
    }

    private static void ConsumeSpell(Character caster, SpellId spell)
    {
        if (!caster.Spells.RemoveMemorized(spell))
        {
            throw new InvalidOperationException(
                "The pending memorized spell could not be consumed.");
        }
    }
}
