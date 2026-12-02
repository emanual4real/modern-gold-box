using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class KnightStartingEquipmentService
{
    public void Initialize(
        Character character,
        ItemId firstItemId)
    {
        ArgumentNullException.ThrowIfNull(character);
        var items = new[]
        {
            Create(firstItemId, 36, 47, 36, 450),
            Create(new(firstItemId.Value + 1), 18, 0, 18, 50),
            Create(new(firstItemId.Value + 2), 37, 0, 37, 60),
        };
        character.AddItem(items[0]);
        character.InsertItemAfter(items[0].Id, items[1]);
        character.InsertItemAfter(items[0].Id, items[2]);
        character.Runtime.ItemCount = 3;
    }

    private static Item Create(
        ItemId id,
        byte type,
        byte secondNameId,
        byte thirdNameId,
        ushort weight) =>
        new(
            id,
            string.Empty,
            new(type),
            new StandardItemData(0, new(0), 0),
            0,
            secondNameId,
            thirdNameId)
        {
            Weight = weight,
        };
}
