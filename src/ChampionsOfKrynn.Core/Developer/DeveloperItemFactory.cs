// Developer tool: not present in the Pascal source (see DeveloperCommand.cs).

using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Developer;

namespace ChampionsOfKrynn.Core.Developer;

/// <summary>Builds an identified item of a chosen type without rolling
/// dice. Weight, default quantity, value and name components come from the
/// source's random-item tables in <see cref="RandomItemGenerator"/>, with
/// the plus fixed instead of rolled.</summary>
public static class DeveloperItemFactory
{
    // Name-part ids: 111..115 are "+1".."+5" and 116..118 are "-1".."-3".
    private const byte PlusNameBase = 110;
    private const byte MinusNameBase = 115;
    private const byte HighestNamePart = 123;

    public static Item Create(
        ItemId id,
        DeveloperGiveItemCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var kind = command.Type;
        var plusName = command.Plus switch
        {
            > 0 => checked((byte)(PlusNameBase + command.Plus)),
            < 0 => checked((byte)(MinusNameBase - command.Plus)),
            _ => (byte)0,
        };

        // The same component layout RandomItemGenerator.GenerateEquipment
        // uses for these types; any other type is named by its own part.
        byte first = 0;
        byte second = plusName;
        var third = kind <= HighestNamePart ? kind : (byte)0;
        switch (kind)
        {
            case 31:
                first = plusName;
                second = 48;
                break;
            case >= 32 and <= 36:
                first = plusName;
                second = 47;
                break;
            case 59:
                first = plusName;
                second = 49;
                third = 46;
                break;
        }

        return new Item(
            id,
            string.Empty,
            new ItemTypeId(kind),
            new StandardItemData(
                command.Charges,
                command.Effect,
                command.Special),
            first,
            second,
            third)
        {
            Plus = command.Plus,
            Cursed = command.Cursed,
            UnidentifiedMask = 0,
            Weight = RandomItemGenerator.Weight(kind),
            Quantity = command.Quantity ?? RandomItemGenerator.Quantity(kind),
            Value = command.Plus > 0
                ? RandomItemGenerator.Value(kind, command.Plus)
                : (ushort)0,
        };
    }
}
