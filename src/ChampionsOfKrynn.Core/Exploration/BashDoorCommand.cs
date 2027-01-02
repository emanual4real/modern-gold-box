using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Exploration;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed class BashDoorCommand
{
    private readonly IRandom random;

    public BashDoorCommand(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public BashDoorResult Execute(
        Party party,
        bool heldBarrier)
    {
        ArgumentNullException.ThrowIfNull(party);
        var attempt = LockedDoorRules.Bash(
            [.. party.Members.Select(member => (
                member.Abilities[Ability.Strength].Current, member.Progression.ExceptionalStrength))],
            heldBarrier, random);
        return attempt.Opener is { } index
            ? new(true, party.Members[index].Identity.Id, attempt.Rolls, attempt.ClearsBash)
            : new(false, null, attempt.Rolls, attempt.ClearsBash);
    }
}
