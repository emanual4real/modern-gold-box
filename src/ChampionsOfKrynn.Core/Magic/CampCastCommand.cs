using ChampionsOfKrynn.Core.Characters;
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
        return Execute(caster, [target], spell);
    }

    public CampCastResult Execute(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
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

        var memorized = caster.Spells.Memorized.Any(slot =>
            slot is { Pending: false } && slot.Spell == spell);
        if (!memorized)
        {
            return CampCastResult.Failure(spell, "That spell is not currently memorized.");
        }

        var definition = KnownSpellDefinitions.All.FirstOrDefault(
            candidate => candidate.Id == spell);
        if (definition is null)
        {
            return CampCastResult.Failure(
                spell,
                "That spell has no source definition.");
        }

        if (definition.Targeting == 0)
        {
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

        if (!caster.Spells.RemoveMemorized(spell))
        {
            throw new InvalidOperationException("The selected memorized spell could not be consumed.");
        }

        var result = dispatcher.Dispatch(caster, targets, spell);
        return result.WithPresentationEvents(
            CastMessage(caster, spell, "casts"));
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
