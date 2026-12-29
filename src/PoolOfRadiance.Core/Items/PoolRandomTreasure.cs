using ModernGoldBox.Core;
using ModernGoldBox.Core.Items;

namespace PoolOfRadiance.Core.Items;

/// <summary>
/// The random items of a script's treasure: a kind picked for each roll (OVL03.PAS:1363-1403, AddLootCommand) and the item
/// of that kind (OVL21.PAS:510-710, BuildTreasureItem).
/// </summary>
public static class PoolRandomTreasure
{
    private const byte Javelin = 0x15, Quarrel = 0x1C, Arrow = 0x49, Bracers = 0x4D, ElvenKind = 0x5D;
    private const byte MagicUserScroll = 0x3D, ClericScroll = 0x3E;
    private const byte AllNamesHidden = 6, BaseNameShown = 4;

    // POOLVARS.PAS:2737, TreasureItemRows (DS:0970): words 0 to $98. A row is three name ids, the weight, the value and
    // three effect bytes. The rows from $89 lie past the storage the decompilation declares; checked against START.EXE.
    private static readonly ushort[] Rows =
    [
        0,
        0xBB, 0xA7, 0x40, 1, 800, 3, 3, 0, // $01
        0xEF, 0xA7, 0x40, 1, 1100, 1, 0x52, 0, // $09
        0xB9, 0xA7, 0x40, 1, 400, 1, 0x55, 0, // $11
        0xAD, 0xA7, 0x40, 1, 450, 1, 0x50, 0, // $19
        0xF0, 0xA7, 0x41, 1, 2100, 0x38, 0x38, 0, // $21
        0xEE, 0xA7, 0x42, 1, 5000, 0, 0x1B, 0x80, // $29
        0x9D, 0xA7, 0x45, 1, 6000, 0x14, 0x33, 0, // $31
        0xCE, 0xA7, 0x45, 1, 11000, 0x1E, 0x58, 0, // $39
        0xE1, 0xA7, 0x45, 1, 5000, 0x14, 0x54, 0, // $41
        0xE2, 0xA7, 0x64, 10, 15000, 0, 0x26, 0x83, // $49
        0, 0x6F, 0xB6, 1, 10000, 5, 0x51, 0, // $51
        0xE4, 0xA7, 0x77, 1, 16000, 0x14, 0x57, 0, // $59
        0xAA, 0xA7, 0x58, 25, 17500, 0, 0x59, 0x85, // $61
        0x9D, 0xA7, 0x15, 20, 3000, 1, 0x53, 0, // $69
        0xF2, 0xA7, 0x45, 1, 5000, 0x14, 0x2F, 0, // $71
        0xCD, 0xA7, 0x42, 1, 5000, 0, 0x3D, 0x81, // $79
        0xE3, 0xA7, 0x42, 1, 7500, 0, 0x38, 0x8B, // $81
        0xBA, 0xA7, 0x49, 150, 25000, 0, 0, 0, // $89
        0xE5, 0xA7, 0x58, 25, 6000, 0, 0x48, 0x86, // $91
    ];

    /// <summary>The items of <paramref name="rolls"/> rolls, in the order they were rolled.</summary>
    public static IReadOnlyList<Item> Roll(int rolls, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var items = new List<Item>();
        byte? kind = null;
        for (var roll = 0; roll < rolls; roll++)
        {
            kind = RollKind(kind, random);
            // SOURCE DEFECT (C# requirement): OVL03.PAS:1370-1374, a second roll of 48 or 49 keeps the kind of the roll
            // before; on the first roll that kind was never set, and the port adds no item.
            if (kind is { } built)
            {
                items.Add(Build(built, random));
            }
        }
        return items;
    }

    private static byte? RollKind(byte? previous, IRandom random)
    {
        var chance = random.Next(1, 100);
        switch (chance)
        {
            case <= 60:
                var second = random.Next(1, 100);
                return second switch
                {
                    45 => (byte)';',
                    <= 47 or (>= 50 and <= 59) => (byte)second,
                    // SOURCE DEFECT: OVL03.PAS:1370-1374, 48 and 49 pick no kind and the one before stays.
                    48 or 49 => previous,
                    <= 90 => random.Next(1, 10) switch
                    {
                        <= 4 => (byte)'$',
                        <= 7 => (byte)'#',
                        8 => (byte)'"',
                        9 => (byte)'%',
                        _ => (byte)'&',
                    },
                    <= 94 => Arrow,
                    <= 97 => ElvenKind,
                    _ => Bracers,
                };
            case <= 85:
                return MagicUserScroll;
            case <= 92:
                return ClericScroll;
            case <= 98:
                return random.Next(1, 16) switch
                {
                    <= 7 => (byte)'G',
                    <= 9 => (byte)'F',
                    10 => (byte)'T',
                    <= 12 => (byte)'N',
                    <= 14 => (byte)'O',
                    15 => (byte)'\\',
                    _ => (byte)'C',
                };
            default:
                return (byte)'E';
        }
    }

    /// <summary>The item of a kind.</summary>
    // SOURCE DEFECT: OVL21.PAS:553-627, kinds with no entry of their own weigh 40 and come in tens.
    public static Item Build(byte kind, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var item = new Item("", kind, new byte[3], 0, 0, false, AllNamesHidden, false, 0, 0, 0, 0, 0, 0, null);
        var row = 0;
        switch (kind)
        {
            case >= 1 and <= 0x3B or Arrow or Bracers or ElvenKind:
                row = BuildMagicArms(item, random);
                break;
            case MagicUserScroll or ClericScroll:
                BuildScroll(item, random);
                break;
            case 0x3F:
                row = 0x49;
                break;
            case 0x43:
                row = 0x91;
                break;
            case 0x45:
                row = random.Next(1, 10) switch { 1 => 0x29, <= 6 => 0x79, _ => 0x81 };
                break;
            // SOURCE DEFECT: OVL21.PAS:690-697, the die is 2 to 4, so row $31 is never taken and a 4 takes no row.
            case 0x4E:
                row = (random.Next(1, 3) + 1) switch { 2 => 0x41, 3 => 0x71, _ => 0 };
                break;
            case 0x4F:
                row = 0x39;
                break;
            case 0x54:
                row = 9;
                break;
            case 0x5C:
                row = 0x61;
                break;
            // SOURCE DEFECT: OVL21.PAS:702-710, an 11 on the d11 takes no row.
            case 0x47:
                row = random.Next(1, 11) switch { <= 5 => 0x11, <= 8 => 1, 9 => 0x19, 10 => 0x51, _ => 0 };
                break;
            case 0x46:
                row = random.Next(1, 10) <= 7 ? 0x59 : 0x89;
                break;
        }
        if (row != 0)
        {
            Take(item, row);
        }
        return item;
    }

    // A weapon or armor with a bonus: the row, if any, that replaces its values.
    private static int BuildMagicArms(Item item, IRandom random)
    {
        var bonus = random.Next(1, 20) switch { <= 14 => 1, <= 19 => 2, _ => 3 };
        var kind = item.Type;
        var named = (byte)(bonus + 0xA1);
        var plus = bonus;
        var row = 0;
        byte[] names;
        switch (kind)
        {
            case Javelin:
                // SOURCE DEFECT: OVL21.PAS:543-548, a 5 takes the row at $90, a word before the row at $91, so the
                // values are shifted by one.
                if (random.Next(1, 5) == 5)
                {
                    row = 0x90;
                }
                names = [0, named, Javelin];
                break;
            case Quarrel:
                names = [0, named, Quarrel];
                break;
            case 0x32 or 0x33:
                names = [named, 0x31, kind];
                item.UnidentifiedMask = BaseNameShown;
                break;
            case 0x34:
                names = [named, 0x32, kind];
                item.UnidentifiedMask = BaseNameShown;
                break;
            case >= 0x35 and <= 0x3A:
                names = [named, 0x30, kind];
                item.UnidentifiedMask = BaseNameShown;
                break;
            case Arrow:
                names = [0, named, 0x3D];
                break;
            case Bracers:
                plus = (bonus * 2) + 2;
                names = [(byte)(plus switch { 4 => 0xDD, 6 => 0xDE, _ => 0xDC }), 0xA7, 0x4F];
                break;
            case ElvenKind:
                names = [named, 0xE0, 0x42];
                break;
            default:
                names = [0, named, kind];
                break;
        }
        item.NameIds = names;
        item.Plus = (sbyte)plus;
        var (weight, quantity) = kind switch
        {
            1 or 0x0D or 0x0E or 0x23 => (75, 0),
            2 or 0x14 or 0x1D or 0x1F or 0x20 or 0x21 or 0x27 or 0x2A or 0x2C or 0x2E or 0x3B => (50, 0),
            3 or 0x18 or 0x28 => (125, 0),
            4 or 0x0F or 0x17 or 0x22 or 0x2B or 0x2D or 0x33 => (100, 0),
            5 or 0x0C or 0x11 or 0x13 or 0x32 => (150, 0),
            6 => (15, 0),
            7 => (30, 0),
            8 or Bracers => (10, 0),
            9 => (25, 5),
            0x0A or 0x1A or 0x24 => (60, 0),
            0x0B or 0x10 or 0x19 or 0x1B or 0x29 or 0x2F => (80, 0),
            0x12 => (175, 0),
            Javelin => (20, 0),
            0x16 or 0x1E => (40, 0),
            0x25 => (35, 0),
            0x26 or 0x35 => (250, 0),
            0x34 => (200, 0),
            0x36 or 0x38 => (400, 0),
            0x37 => (300, 0),
            0x39 => (350, 0),
            0x3A => (450, 0),
            ElvenKind => (1, 0),
            _ => (40, 10),
        };
        (item.Weight, item.Quantity) = ((ushort)weight, (byte)quantity);
        item.Value = (ushort)(plus * kind switch
        {
            0x3B => 2500,
            Arrow or Quarrel => 150,
            0x35 or 0x36 or Bracers => 3000,
            0x37 or 0x38 => 3500,
            0x39 => 4000,
            0x3A => 5000,
            _ => 2000,
        });
        return row;
    }

    // One to three spells, each from one of three level bands; a band is worth 300 gold a step.
    private static void BuildScroll(Item item, IRandom random)
    {
        var count = random.Next(1, 3);
        var magicUser = item.Type == MagicUserScroll;
        item.NameIds = [0, (byte)(count + 0xD1), (byte)(magicUser ? 0xD1 : 0xD0)];
        item.Plus = 1;
        item.Weight = 25;
        var spells = new byte[3];
        for (var index = 0; index < count; index++)
        {
            var band = random.Next(1, 3);
            spells[index] = (byte)((magicUser, band) switch
            {
                (true, 1) => random.Next(1, 13) + 8,
                (true, 2) => random.Next(1, 7) + 0x1C,
                (true, _) => random.Next(1, 11) + 0x2C,
                (false, 1) => random.Next(1, 8),
                (false, 2) => random.Next(1, 7) + 0x15,
                (false, _) => random.Next(1, 9) + 0x23,
            });
            item.Value += (ushort)(band * 300);
        }
        SetLastBytes(item, spells[0], spells[1], spells[2]);
        item.ScrollSpells = [.. spells.Select(spell => new ScrollSpell(spell, false))];
    }

    // OVL21.PAS:716-733: the row's names, weight, value and effects; a bonus of 1, or 2 for the row at $61.
    private static void Take(Item item, int row)
    {
        item.NameIds = [(byte)Rows[row], (byte)Rows[row + 1], (byte)Rows[row + 2]];
        var bonus = (sbyte)(row == 0x61 ? 2 : 1);
        item.Plus = bonus;
        item.SaveBonus = bonus;
        item.Weight = Rows[row + 3];
        item.Quantity = 0;
        item.Value = Rows[row + 4];
        SetLastBytes(item, (byte)Rows[row + 5], (byte)Rows[row + 6], (byte)Rows[row + 7]);
    }

    private static void SetLastBytes(Item item, byte first, byte second, byte third) =>
        (item.Charges, item.Effect, item.Special) = (first, second, third);
}
