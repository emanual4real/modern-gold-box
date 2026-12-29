using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Exploration;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed class PickLockCommand
{
    private readonly IRandom random;

    public PickLockCommand(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public PickLockResult Execute(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var attempt = LockedDoorRules.Pick(
            [.. party.Members.Select(member => (
                (int)member.Runtime.GetThiefSkill(1), member.Status == CreatureStatus.Okay))],
            random);
        return attempt.Opener is { } index
            ? new(true, party.Members[index].Identity.Id, attempt.Rolls)
            : new(false, null, attempt.Rolls);
    }
}
