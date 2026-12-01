using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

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
        var rolls = new List<int>(party.Members.Count);
        foreach (var member in party.Members)
        {
            var strength = member.Abilities[Ability.Strength].Current;
            var chance = heldBarrier
                ? GetHeldChance(strength, member.Progression.ExceptionalStrength)
                : GetDoorChance(strength, member.Progression.ExceptionalStrength);
            if (chance is null)
            {
                continue;
            }

            var (sides, maximum) = chance.Value;
            if (sides == 0)
            {
                return new(true, member.Identity.Id, rolls);
            }

            var roll = random.Next(1, sides);
            rolls.Add(roll);
            if (roll <= maximum)
            {
                return new(true, member.Identity.Id, rolls);
            }
        }

        return new(false, null, rolls);
    }

    private static (int Sides, int Maximum)? GetHeldChance(
        byte strength,
        byte exceptionalStrength) =>
        strength switch
        {
            18 when exceptionalStrength is >= 91 and <= 99 => (6, 1),
            18 when exceptionalStrength == 100 => (6, 2),
            19 or 20 => (6, 3),
            21 or 22 => (6, 4),
            23 => (6, 5),
            24 => (8, 7),
            25 => (0, 0),
            _ => null,
        };

    private static (int Sides, int Maximum)? GetDoorChance(
        byte strength,
        byte exceptionalStrength) =>
        strength switch
        {
            >= 3 and <= 7 => (6, 1),
            >= 8 and <= 15 => (6, 2),
            >= 16 and <= 17 => (6, 3),
            18 when exceptionalStrength <= 50 => (6, 3),
            18 when exceptionalStrength <= 99 => (6, 4),
            18 when exceptionalStrength == 100 => (6, 5),
            19 or 20 => (8, 7),
            21 => (10, 9),
            22 or 23 => (12, 11),
            24 => (20, 19),
            25 => (0, 0),
            _ => null,
        };
}
