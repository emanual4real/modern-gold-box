using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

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
        var rolls = new List<int>(party.Members.Count);
        foreach (var member in party.Members)
        {
            var roll = random.Next(1, 100);
            rolls.Add(roll);
            if (roll <= member.Runtime.GetThiefSkill(1) &&
                member.Status == CreatureStatus.Okay)
            {
                return new(true, member.Identity.Id, rolls);
            }
        }

        return new(false, null, rolls);
    }
}
