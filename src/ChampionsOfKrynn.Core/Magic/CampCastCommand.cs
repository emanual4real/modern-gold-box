using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampCastCommand
{
    private readonly IRandom random;
    private readonly CampSpellHandlerDispatcher dispatcher;

    public CampCastCommand(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        dispatcher = new(random);
    }

    public CampCastResult Execute(Character caster, Character target, SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(target);
        return Execute(
            caster,
            [target],
            spell,
            SpellCastSource.Memorized);
    }

    public CampCastResult Execute(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        SpellCastSource? source = null,
        CampCastDecision? decision = null)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(targets);
        if (targets.Count == 0)
        {
            return CampCastResult.Failure(spell, "The spell target selection was canceled.");
        }

        var policy = SpellActivityPolicy.Check(caster, SpellActivity.Cast);
        if (!policy.Allowed)
        {
            return CampCastResult.Failure(spell, policy.FailureReason!);
        }

        source ??= SpellCastSource.Memorized;
        decision ??= new();
        var sourceFailure = ValidateSource(caster, source, spell);
        if (sourceFailure is not null)
        {
            return CampCastResult.Failure(spell, sourceFailure);
        }

        var definition = KnownSpellDefinitions.All.FirstOrDefault(
            candidate => candidate.Id == spell);
        if (definition is null)
        {
            return CampCastResult.Failure(
                spell,
                "That spell has no source definition.");
        }

        if (source.Kind == SpellCastSourceKind.Memorized &&
            !MagicSpellRules.ClassCanCastSpell(
                caster,
                spell,
                inCombat: false))
        {
            return CampCastResult.Failure(
                spell,
                "This character cannot cast that spell outside combat.");
        }

        if (definition.Targeting == 0)
        {
            if (source.Kind == SpellCastSourceKind.Memorized &&
                decision.LoseCombatOnlySpell)
            {
                ConsumeSource(caster, source, spell);
            }
            else if (source.Kind == SpellCastSourceKind.Item &&
                     decision.AcceptCombatOnlyItem)
            {
                return new(
                    false,
                    spell,
                    FailureReason:
                        "That item can only be used in combat.",
                    CombatOnlyItemAccepted: true);
            }

            return CampCastResult.Failure(
                spell,
                "That spell can't be cast outside combat.");
        }

        if (definition.Targeting == 1 &&
            (targets.Count != 1 || !ReferenceEquals(caster, targets[0])))
        {
            return CampCastResult.Failure(
                spell,
                "That spell targets the caster.");
        }

        if (definition.Targeting == 2 && targets.Count != 1)
        {
            return CampCastResult.Failure(
                spell,
                "That spell targets one party member.");
        }

        if (definition.Targeting is not (1 or 2 or 4))
        {
            return CampCastResult.Failure(
                spell,
                "That spell has an unsupported noncombat targeting mode.");
        }

        if (!dispatcher.Supports(spell))
        {
            return CampCastResult.Failure(
                spell,
                "That spell's noncombat handler is not implemented.");
        }

        if (caster.HasEffect(KnownEffectIds.RandomDispelMagic) &&
            random.Next(1, 2) == 1)
        {
            return CampCastResult.Failure(spell, "The spell miscasts.")
                .WithPresentationEvents(
                    CastMessage(caster, spell, "miscasts"));
        }

        while (caster.RemoveEffect(KnownEffectIds.Invisibility))
        {
        }

        if (!ConsumeSource(caster, source, spell))
        {
            throw new InvalidOperationException("The selected memorized spell could not be consumed.");
        }

        var result = dispatcher.Dispatch(caster, targets, spell, source);
        return source.Kind == SpellCastSourceKind.Memorized
            ? result.WithPresentationEvents(
                CastMessage(caster, spell, "casts"))
            : result;
    }

    private string? ValidateSource(
        Character caster,
        SpellCastSource source,
        SpellId spell)
    {
        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            return caster.Spells.Memorized.Any(slot =>
                slot is { Pending: false } && slot.Spell == spell)
                    ? null
                    : "That spell is not currently memorized.";
        }

        if (source.Item is not { } item)
        {
            return "The item spell source has no item.";
        }

        if (!caster.Inventory.Contains(item) ||
            !ScrollCastingRules.IsReadable(item) ||
            !ScrollCastingRules.ContainsSpell(item, spell))
        {
            return "That scroll does not contain the selected spell.";
        }

        return ScrollCastingRules.CanUse(caster, random)
                ? null
                : "The character could not read the scroll.";
    }

    private static bool ConsumeSource(
        Character caster,
        SpellCastSource source,
        SpellId spell)
    {
        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            return caster.Spells.RemoveMemorized(spell);
        }

        var item = source.Item ??
            throw new InvalidOperationException(
                "An item cast requires a source item.");
        return ItemUseService.CompleteScrollUse(
            caster,
            item,
            spell) != ItemUseResult.Unchanged;
    }

    private static SpellPresentationEvent CastMessage(
        Character caster,
        SpellId spell,
        string text) =>
        new(
            SpellPresentationEventKind.CastMessage,
            caster.Identity.Id,
            spell,
            Text: $"{caster.Identity.Name} {text} {KnownSpellNames.Get(spell) ?? $"spell {spell.Value}"}");
}
