using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclTreasureService
{
    private readonly IRandom random;
    private readonly RandomItemGenerator items;
    private readonly Func<byte, IReadOnlyList<Item>>?
        fixedItemLoader;
    private int nextItemId = 1_000_000;

    public EclTreasureService(
        IRandom random,
        Func<byte, IReadOnlyList<Item>>?
            fixedItemLoader = null)
    {
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
        items = new(random);
        this.fixedItemLoader =
            fixedItemLoader;
    }

    public EclTreasureResult Apply(
        IReadOnlyList<ushort> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != 8)
        {
            throw new ArgumentException(
                "ECL TREASURE requires eight values.",
                nameof(values));
        }
        var money = new Money(
            RequireWord(values[0]),
            RequireWord(values[1]),
            RequireWord(values[2]),
            RequireWord(values[3]),
            RequireWord(values[4]),
            RequireWord(values[5]),
            RequireWord(values[6]));
        var treasure = new List<Item>();
        var selector = RequireByte(values[7]);
        if (selector < 0x80)
        {
            var block =
                fixedItemLoader?.Invoke(selector) ??
                throw new InvalidOperationException(
                    $"ECL fixed treasure block {selector} has no item loader.");
            foreach (var item in block)
            {
                treasure.Insert(0, item);
            }
            return new(money, treasure);
        }
        if (selector == byte.MaxValue)
        {
            return new(money, treasure);
        }
        var count =
            selector - 0x80;
        for (var index = 0;
             index < count;
             index++)
        {
            var type = SelectRandomItemType();
            treasure.Insert(
                0,
                items.Generate(
                    new(
                        checked(nextItemId++)),
                    new(type)));
        }
        return new(money, treasure);
    }

    private byte SelectRandomItemType()
    {
        var roll = random.Next(1, 100);
        return roll switch
        {
            <= 20 => SelectRareItem(),
            <= 65 => 39,
            <= 70 => 40,
            <= 80 => 37,
            <= 85 => 59,
            <= 95 => SelectPotion(),
            _ => SelectHighItem(),
        };
    }

    private byte SelectRareItem()
    {
        var branch = random.Next(1, 100);
        if (branch <= 10)
        {
            return random.Next(1, 10) switch
            {
                1 or 2 => 6,
                3 or 4 or 5 or 6 => 8,
                7 or 8 => 70,
                9 => 15,
                10 => 29,
                _ => throw new InvalidOperationException(),
            };
        }
        if (branch <= 25)
        {
            return random.Next(1, 20) switch
            {
                1 or 2 or 3 => 5,
                4 or 5 => 7,
                6 or 7 or 8 => 24,
                9 or 10 => 22,
                11 or 12 => 25,
                13 or 14 => 23,
                15 or 16 => 28,
                17 or 18 => 29,
                _ => 30,
            };
        }
        var subbranch = random.Next(1, 4);
        if (subbranch < 4)
        {
            return random.Next(1, 20) switch
            {
                <= 8 => 18,
                <= 13 => 17,
                14 => 13,
                15 => 16,
                <= 18 => 19,
                _ => 20,
            };
        }
        return random.Next(1, 8) switch
        {
            1 => 1,
            2 or 3 => 4,
            4 or 5 => 8,
            6 => 10,
            7 => 14,
            8 => 71,
            _ => throw new InvalidOperationException(),
        };
    }

    private byte SelectPotion() =>
        random.Next(1, 20) switch
        {
            <= 3 => 31,
            <= 11 => 35,
            <= 16 => 36,
            17 => 32,
            18 => 33,
            _ => 34,
        };

    private byte SelectHighItem() =>
        random.Next(1, 6) switch
        {
            1 or 2 => 50,
            3 or 4 => 48,
            5 => 52,
            6 => 53,
            _ => throw new InvalidOperationException(),
        };

    private static long RequireWord(
        ushort value) =>
        value;

    private static byte RequireByte(
        ushort value) =>
        value <= byte.MaxValue
            ? (byte)value
            : throw new InvalidOperationException(
                $"ECL TREASURE value {value} is not a byte.");
}
