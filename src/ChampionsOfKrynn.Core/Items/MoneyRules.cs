using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Items;

public static class MoneyRules
{
    private static readonly long[] CoinValues =
        [1, 5, 10, 25, 50];

    public static long CoinValueInSteel(Money money)
    {
        ArgumentNullException.ThrowIfNull(money);
        var value = 0L;
        for (var index = 0; index < CoinValues.Length; index++)
        {
            value = checked(
                value +
                CoinValues[index] *
                money[(CoinType)index]);
        }

        return value / CoinValues[4];
    }

    public static int WeightAllowance(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var strength = character.Abilities[Ability.Strength];
        var exceptional = character.Progression.ExceptionalStrength;
        var translated = TranslateStrength(
            strength.Current,
            exceptional);
        return translated switch
        {
            >= 1 and <= 3 => -350,
            >= 4 and <= 5 => -250,
            >= 6 and <= 7 => -150,
            >= 12 and <= 13 => 100,
            >= 14 and <= 15 => 200,
            16 => 350,
            >= 17 and <= 21 =>
                (translated - 17) * 250 + 500,
            >= 22 and <= 26 =>
                (translated - 22) * 1000 + 2000,
            27 => 7500,
            >= 28 and <= 30 =>
                (translated - 28) * 3000 + 9000,
            _ => 0,
        };
    }

    public static long CarryingCapacity(Character character) =>
        checked((long)WeightAllowance(character) + 1500);

    public static void SetCharacterMoney(
        Character character,
        Money money)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(money);
        var oldWeight = character.Money.Weight;
        var newWeight = money.Weight;
        character.Money = money;
        if (newWeight >= oldWeight)
        {
            character.Runtime.Encumbrance = checked((ushort)(
                character.Runtime.Encumbrance +
                newWeight -
                oldWeight));
            return;
        }

        var removed = oldWeight - newWeight;
        character.Runtime.Encumbrance =
            removed >= character.Runtime.Encumbrance
                ? (ushort)0
                : checked((ushort)(
                    character.Runtime.Encumbrance - removed));
    }

    public static bool CheckOverload(
        Character character,
        long weight,
        out long takable)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(weight);
        var capacity = CarryingCapacity(character);
        if (character.Runtime.Encumbrance + weight <= capacity)
        {
            takable = 0;
            return false;
        }

        takable = character.Runtime.Encumbrance > capacity
            ? 0
            : capacity - character.Runtime.Encumbrance;
        return true;
    }

    public static Money CoinsInSteel(long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        return Money.Empty with { Steel = amount };
    }

    public static Money CoinsInSteel(Money money, ushort amount)
    {
        ArgumentNullException.ThrowIfNull(money);
        return money with
        {
            Silver = 0,
            Copper = 0,
            Bronze = 0,
            Platinum = 0,
            Steel = amount,
        };
    }

    public static TreasureState DetermineTreasure(
        Money pool,
        bool hasItems)
    {
        ArgumentNullException.ThrowIfNull(pool);
        return new(pool, hasItems);
    }

    public static sbyte RandomBonus(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return random.Next(1, 10) == 10 ? (sbyte)2 : (sbyte)1;
    }

    private static int TranslateStrength(
        byte strength,
        byte exceptional)
    {
        if (strength is >= 0 and <= 17)
        {
            return strength;
        }

        if (strength is >= 19 and <= 25)
        {
            return strength + 5;
        }

        if (strength != 18)
        {
            return 0;
        }

        return exceptional switch
        {
            100 => 23,
            >= 91 => 22,
            >= 76 => 21,
            >= 51 => 20,
            >= 1 => 19,
            _ => 18,
        };
    }
}
