using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class NoncombatSpellTargetService
{
    private CharacterId? lastTargetId;

    public NoncombatTargetSelection Select(
        Party party,
        SpellDefinition spell,
        Character? chosenTarget = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(spell);
        if (party.Members.Count == 0)
        {
            return new([], false);
        }

        var caster = party.Current ??
            throw new InvalidOperationException(
                "A party must have a selected caster.");
        lastTargetId ??= caster.Identity.Id;
        return spell.Targeting switch
        {
            1 => new([caster], true),
            2 => SelectOne(party, chosenTarget),
            4 => new(party.Members.ToArray(), true),
            _ => new([], false),
        };
    }

    public CharacterId? LastTargetId => lastTargetId;

    public void ClearLastTarget() =>
        lastTargetId = null;

    private NoncombatTargetSelection SelectOne(
        Party party,
        Character? chosenTarget)
    {
        if (chosenTarget is not null &&
            !party.Members.Contains(chosenTarget))
        {
            return CancelRememberedTarget(party);
        }

        var target = chosenTarget;
        if (target is null &&
            lastTargetId is { } remembered &&
            party.Members.Any(member =>
                member.Identity.Id == remembered))
        {
            target = party.Members.First(
                member => member.Identity.Id == remembered);
        }

        if (target is null)
        {
            target = party.Current;
        }

        if (target is null)
        {
            return new([], false);
        }

        lastTargetId = target.Identity.Id;
        return new([target], true);
    }

    public NoncombatTargetSelection CancelRememberedTarget(
        Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        lastTargetId = null;
        return new([], false);
    }
}
