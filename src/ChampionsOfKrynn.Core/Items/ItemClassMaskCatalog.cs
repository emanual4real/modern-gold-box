namespace ChampionsOfKrynn.Core.Items;

public sealed class ItemClassMaskCatalog
{
    private readonly IReadOnlyDictionary<ItemTypeId, byte> masks;

    public ItemClassMaskCatalog(
        IEnumerable<KeyValuePair<ItemTypeId, byte>> masks)
    {
        ArgumentNullException.ThrowIfNull(masks);
        this.masks = masks.ToDictionary();
    }

    public byte Require(ItemTypeId type)
    {
        if (!masks.TryGetValue(type, out var mask))
        {
            throw new InvalidOperationException(
                $"No class mask is defined for item type {type.Value}.");
        }

        return mask;
    }
}
