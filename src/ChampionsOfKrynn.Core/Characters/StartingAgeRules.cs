using Krynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Characters;

public static class StartingAgeRules
{
    private static readonly AgeRoll[,] Table =
    {
        { new(250, 10, 10), new(0, 0, 0), new(150, 5, 6), new(150, 5, 6), new(150, 5, 6), new(250, 10, 10), new(150, 5, 4), new(130, 5, 6) },
        { new(250, 10, 10), new(0, 0, 0), new(150, 5, 6), new(150, 5, 6), new(150, 5, 6), new(250, 10, 10), new(150, 5, 4), new(130, 5, 6) },
        { new(40, 3, 6), new(0, 0, 0), new(22, 3, 4), new(22, 3, 4), new(22, 3, 4), new(40, 3, 6), new(22, 3, 8), new(22, 3, 4) },
        { new(60, 3, 10), new(0, 0, 0), new(60, 3, 6), new(60, 3, 6), new(60, 3, 6), new(60, 3, 10), new(22, 3, 4), new(22, 3, 6) },
        { new(60, 3, 10), new(0, 0, 0), new(60, 3, 6), new(60, 3, 6), new(60, 3, 6), new(60, 3, 10), new(22, 3, 4), new(22, 3, 6) },
        { new(33, 3, 6), new(0, 0, 0), new(22, 3, 4), new(22, 3, 4), new(22, 3, 6), new(33, 3, 6), new(20, 2, 4), new(22, 1, 4) },
        { new(18, 1, 4), new(18, 1, 4), new(15, 1, 4), new(17, 1, 4), new(20, 1, 4), new(24, 2, 4), new(18, 1, 4), new(20, 1, 4) },
    };

    public static ushort Calculate(
        Race race,
        CharacterClass characterClass,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (race is < Race.SilvanestiElf or > Race.Human)
        {
            throw new ArgumentOutOfRangeException(nameof(race));
        }

        var sourceClass = characterClass switch
        {
            CharacterClass.ClericFighter or
                CharacterClass.ClericFighterMage or
                CharacterClass.ClericRanger or
                CharacterClass.ClericMage =>
                    CharacterClass.Cleric,
            CharacterClass.FighterMage or
                CharacterClass.FighterMageThief or
                CharacterClass.MageThief or
                CharacterClass.ClericThief =>
                    CharacterClass.Mage,
            CharacterClass.FighterThief =>
                CharacterClass.Fighter,
            <= CharacterClass.Knight =>
                characterClass,
            _ => throw new ArgumentOutOfRangeException(
                nameof(characterClass)),
        };
        var roll = Table[(int)race, (int)sourceClass];
        if ((int)characterClass > (int)CharacterClass.Knight)
        {
            return checked((ushort)(
                roll.Base + roll.Dice * roll.Sides));
        }

        var total = roll.Base;
        for (var die = 0; die < roll.Dice; die++)
        {
            total += random.Next(1, roll.Sides);
        }

        return checked((ushort)total);
    }

    private readonly record struct AgeRoll(
        int Base,
        int Dice,
        int Sides);
}
