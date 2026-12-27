using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Formats.Items;

public sealed class ItemRecordMapper
{
    public const byte ClericScrollItemType = 39;
    public const byte MageScrollItemType = 40;
    private const byte SpellIdMask = 0x7F;
    private const byte PendingFlag = 0x80;

    public Item ToDomain(ItemRecordDto record, ItemId id)
    {
        ArgumentNullException.ThrowIfNull(record);
        var item = new Item(
            id,
            record.Name.Value,
            record.ItemType,
            MapVariant(record),
            record.NameIds.Span[0],
            record.NameIds.Span[1],
            record.NameIds.Span[2])
        {
            Plus = record.Plus,
            SaveBonus = record.SaveBonus,
            Equipped = record.Equipped != 0,
            UnidentifiedMask = record.UnidentifiedMask,
            Cursed = record.Cursed != 0,
            Weight = record.Weight,
            Quantity = record.Quantity,
            Value = record.Value,
        };

        return item;
    }

    public ItemRecordDto ToRecord(Item item, ItemRecordDto? preservation = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        var record = CopyPreservedFields(preservation);
        record.SetName(PascalString40.Create(item.Name));
        record.SetNameIds(
        [
            item.FirstNameId,
            item.SecondNameId,
            item.ThirdNameId,
        ]);
        record.SetItemType(item.Type.Value);
        record.SetCoreData(
            item.Plus,
            item.SaveBonus,
            item.Equipped ? (byte)1 : (byte)0,
            item.UnidentifiedMask,
            item.Cursed ? (byte)1 : (byte)0,
            item.Weight,
            item.Quantity,
            item.Value);
        record.SetVariant(EncodeVariant(item.Variant));
        return record;
    }

    private static ItemVariant MapVariant(ItemRecordDto record)
    {
        var bytes = record.Variant.Span;
        return IsReadableScroll(record.ItemType.Value)
            ? new ScrollData(
                MapScrollSpell(bytes[0]),
                MapScrollSpell(bytes[1]),
                MapScrollSpell(bytes[2]))
            : new StandardItemData(bytes[0], bytes[1], bytes[2]);
    }

    private static ScrollSpell MapScrollSpell(byte value) =>
        new(SpellId.FromChampions((byte)(value & SpellIdMask)), (value & PendingFlag) != 0);

    private static byte[] EncodeVariant(ItemVariant variant) => variant switch
    {
        StandardItemData standard => [standard.Charges, standard.Effect, standard.Special],
        ScrollData scroll =>
        [
            EncodeScrollSpell(scroll.First),
            EncodeScrollSpell(scroll.Second),
            EncodeScrollSpell(scroll.Third),
        ],
        _ => throw new ArgumentException($"Unsupported item variant {variant.GetType().Name}.", nameof(variant)),
    };

    private static byte EncodeScrollSpell(ScrollSpell scrollSpell) =>
        (byte)(scrollSpell.Spell.ChampionsNumber | (scrollSpell.Pending ? PendingFlag : 0));

    private static bool IsReadableScroll(byte itemType) =>
        itemType is ClericScrollItemType or MageScrollItemType;

    private static ItemRecordDto CopyPreservedFields(ItemRecordDto? source)
    {
        var record = new ItemRecordDto();
        if (source is null)
        {
            return record;
        }

        record.InUse = source.InUse;
        record.SetNextPointer(source.NextPointer.Span);
        record.SetNameIds(source.NameIds.Span);
        return record;
    }
}
