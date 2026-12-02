using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Items;

public sealed class StartingMoneyService
{
    public Money Initialize(
        Character character,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        var total = 0;
        var classCount = 0;
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            if (character.Progression.ClassLevels[classIndex] <= 0)
            {
                continue;
            }

            switch (classIndex)
            {
                case 7:
                    total = Roll(random, 1, 4);
                    break;
                case 2 or 4:
                    total += Roll(random, 5, 4);
                    break;
                case 0:
                    total += Roll(random, 3, 6);
                    break;
                case 5:
                    total += Roll(random, 2, 4);
                    break;
                case 6:
                    total += Roll(random, 2, 6);
                    break;
            }

            classCount++;
        }

        if (classCount == 0)
        {
            throw new InvalidOperationException(
                "Starting money requires at least one class level.");
        }

        // SOURCE DEFECT: The Pascal loop counter is 8 here, so the Knight
        // condition is always true and all class totals use averaging.
        var steel = total / classCount * 5;
        steel += steel * 20 / 100;
        var result = character.Money with
        {
            Silver = 0,
            Copper = 0,
            Bronze = 0,
            Platinum = 0,
            Steel = steel,
        };
        character.Money = result;
        return result;
    }

    private static int Roll(
        IRandom random,
        int dice,
        int sides)
    {
        var total = 0;
        for (var die = 0; die < dice; die++)
        {
            total += random.Next(1, sides);
        }

        return total;
    }
}
