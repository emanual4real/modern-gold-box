using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Items;

public sealed class ItemRecordDto
{
    private readonly byte[] nextPointer = new byte[4];
    private readonly byte[] nameIds = new byte[3];
    private readonly byte[] variant = new byte[3];

    public ItemRecordDto()
    {
    }

    public PascalString40 Name { get; internal set; } = PascalString40.Create(string.Empty);
    public byte InUse { get; internal set; }
    public ReadOnlyMemory<byte> NextPointer => nextPointer;
    public ItemTypeId ItemType { get; private set; }
    public ReadOnlyMemory<byte> NameIds => nameIds;
    public sbyte Plus { get; private set; }
    public sbyte SaveBonus { get; private set; }
    public byte Equipped { get; private set; }
    public byte UnidentifiedMask { get; private set; }
    public byte Cursed { get; private set; }
    public ushort Weight { get; private set; }
    public byte Quantity { get; private set; }
    public ushort Value { get; private set; }
    public ReadOnlyMemory<byte> Variant => variant;

    public void SetNextPointer(ReadOnlySpan<byte> value) => CopyExact(value, nextPointer, nameof(NextPointer));
    public void SetNameIds(ReadOnlySpan<byte> value) => CopyExact(value, nameIds, nameof(NameIds));
    public void SetVariant(ReadOnlySpan<byte> value) => CopyExact(value, variant, nameof(Variant));

    internal void SetItemType(byte value) => ItemType = new(value);
    internal void SetName(PascalString40 name) => Name = name ?? throw new ArgumentNullException(nameof(name));

    internal void SetCoreData(
        sbyte plus,
        sbyte saveBonus,
        byte equipped,
        byte unidentifiedMask,
        byte cursed,
        ushort weight,
        byte quantity,
        ushort value)
    {
        Plus = plus;
        SaveBonus = saveBonus;
        Equipped = equipped;
        UnidentifiedMask = unidentifiedMask;
        Cursed = cursed;
        Weight = weight;
        Quantity = quantity;
        Value = value;
    }

    internal byte[] SerializedName()
    {
        var result = new byte[PascalString40.SerializedLength];
        Name.WriteTo(result);
        return result;
    }

    private static void CopyExact(ReadOnlySpan<byte> source, Span<byte> destination, string field)
    {
        if (source.Length != destination.Length)
        {
            throw new ArgumentException($"The {field} field requires {destination.Length} bytes.", field);
        }

        source.CopyTo(destination);
    }
}
