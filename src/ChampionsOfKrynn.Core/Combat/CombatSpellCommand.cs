using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellCommand
{
    private readonly CombatSpellCatalog catalog;
    private readonly IRandom random;

    public CombatSpellCommand(
        CombatSpellCatalog catalog,
        IRandom? random = null)
    {
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.random = random ?? new SystemRandom();
    }

    public CombatSpellCastOutcome Begin(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        SpellId spell,
        SpellCastSource? source = null)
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

        source ??= SpellCastSource.Memorized;
        ValidateSource(caster.Character, source, spell);
        if (source.Kind == SpellCastSourceKind.Memorized &&
            !MagicSpellRules.ClassCanCastSpell(
                caster.Character,
                spell,
                inCombat: true))
        {
            throw new InvalidOperationException(
                "This character cannot cast that spell in combat.");
        }

        var profile = catalog.Get(spell);
        if (!profile.CombatAllowed)
        {
            throw new InvalidOperationException("That is a camp-only spell.");
        }

        if (caster.Character.HasEffect(KnownEffectIds.RandomDispelMagic) &&
            random.Next(1, 2) == 1)
        {
            return new(
                spell,
                caster.Character.Identity.Id,
                target.Character.Identity.Id,
                false,
                false,
                [
                    new(
                        SpellPresentationEventKind.CastMessage,
                        caster.Character.Identity.Id,
                        spell,
                        Text: $"{caster.Character.Identity.Name} miscasts " +
                            (KnownSpellNames.Get(spell) ?? $"spell {spell.Value}"))
                ],
                source,
                Succeeded: false,
                FailureReason: "The spell miscasts.");
        }

        var definition = KnownSpellDefinitions.All.FirstOrDefault(
            candidate => candidate.Id == spell);
        var spellRange = definition is null
            ? profile.Range
            : MagicSpellRules.CalculateSpellRange(
                caster.Character,
                definition,
                castByItem:
                    source.Kind == SpellCastSourceKind.Item);
        var line = session.WalkLine(
            caster.Character.Identity.Id,
            target.Position,
            spellRange);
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

        while (caster.Character.RemoveEffect(
                   KnownEffectIds.Invisibility))
        {
        }
        if (profile.InitiativeDelay == 0)
        {
            ConsumeSpell(caster.Character, spell, source);
            caster.QueuedSpell = null;
            caster.QueuedSpellSource = null;
            caster.Initiative = 0;
            caster.Movement = 0;
            return new(
                spell,
                caster.Character.Identity.Id,
                target.Character.Identity.Id,
                false,
                true,
                source.Kind == SpellCastSourceKind.Memorized
                    ? CreatePresentationEvents(caster, target, spell)
                    : null,
                source);
        }

        caster.QueuedSpell = spell;
        caster.QueuedSpellSource = source;
        caster.Target = target.Character.Identity.Id;
        caster.Initiative = Math.Max(1, caster.Initiative - profile.InitiativeDelay);
        session.ReorderCurrentAfterCastDelay();
        return new(
            spell,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            true,
            false,
            Source: source);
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

        var source = caster.QueuedSpellSource ??
            SpellCastSource.Memorized;
        ConsumeSpell(caster.Character, spell, source);
        caster.QueuedSpell = null;
        caster.QueuedSpellSource = null;
        caster.Initiative = 0;
        caster.Movement = 0;
        return new(
            spell,
            caster.Character.Identity.Id,
            target,
            true,
            true,
            source.Kind == SpellCastSourceKind.Memorized
                ? CreatePresentationEvents(
                    caster,
                    session.GetCombatant(target),
                    spell)
                : null,
            source);
    }

    public CombatSpellCastOutcome ResolveCanceledTarget(
        CombatantState caster,
        SpellId spell,
        SpellCastSource source,
        bool forceAbort = false,
        bool abortConfirmed = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(source);
        if (!forceAbort && !abortConfirmed)
        {
            return new(
                spell,
                caster.Character.Identity.Id,
                caster.Character.Identity.Id,
                false,
                false,
                Source: source,
                Succeeded: false,
                RetryTargetSelection: true,
                FailureReason: "The target selection was canceled.");
        }

        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            ConsumeSpell(caster.Character, spell, source);
        }

        caster.QueuedSpell = null;
        caster.QueuedSpellSource = null;
        caster.Initiative = 0;
        caster.Movement = 0;
        return new(
            spell,
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            false,
            false,
            Source: source,
            Succeeded: false,
            Aborted: true,
            FailureReason: "The spell was aborted.");
    }

    private static void ConsumeSpell(
        Character caster,
        SpellId spell,
        SpellCastSource source)
    {
        var consumed = source.Kind == SpellCastSourceKind.Memorized
            ? caster.Spells.RemoveMemorized(spell)
            : ItemUseService.CompleteScrollUse(
                caster,
                source.Item!,
                spell) != ItemUseResult.Unchanged;
        if (!consumed)
        {
            throw new InvalidOperationException(
                "The pending spell source could not be consumed.");
        }
    }

    private void ValidateSource(
        Character caster,
        SpellCastSource source,
        SpellId spell)
    {
        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            if (!caster.Spells.Memorized.Any(slot =>
                    slot is { Pending: false } && slot.Spell == spell))
            {
                throw new InvalidOperationException(
                    "That spell is not currently memorized.");
            }

            return;
        }

        var item = source.Item ??
            throw new InvalidOperationException(
                "The item spell source has no item.");
        if (!caster.Inventory.Contains(item) ||
            !ScrollCastingRules.IsReadable(item) ||
            !ScrollCastingRules.ContainsSpell(item, spell))
        {
            throw new InvalidOperationException(
                "That scroll does not contain the selected spell.");
        }

        if (!ScrollCastingRules.CanUse(caster, random))
        {
            throw new InvalidOperationException(
                "The character could not read the scroll.");
        }
    }

    private static IReadOnlyList<SpellPresentationEvent> CreatePresentationEvents(
        CombatantState caster,
        CombatantState target,
        SpellId spell)
    {
        var facing = (byte)CombatGeometry.DirectionToward(
            caster.Position,
            target.Position);
        return
        [
            new(
                SpellPresentationEventKind.CastMessage,
                caster.Character.Identity.Id,
                spell,
                Text: $"{caster.Character.Identity.Name} Casts a Spell: " +
                    (KnownSpellNames.Get(spell) ?? $"spell {spell.Value}")),
            new(
                SpellPresentationEventKind.CasterFacesTarget,
                caster.Character.Identity.Id,
                spell,
                target.Character.Identity.Id,
                Origin: caster.Position,
                Destination: target.Position,
                IconFacing: facing),
            new(
                SpellPresentationEventKind.ProjectileAnimation,
                caster.Character.Identity.Id,
                spell,
                target.Character.Identity.Id,
                Origin: caster.Position,
                Destination: target.Position,
                IconFacing: facing),
        ];
    }
}
