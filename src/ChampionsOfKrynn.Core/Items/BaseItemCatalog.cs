namespace ChampionsOfKrynn.Core.Items;

public sealed class BaseItemCatalog
{
    private readonly IReadOnlyDictionary<ItemTypeId, BaseItemDefinition> definitions;

    public BaseItemCatalog(
        IEnumerable<KeyValuePair<ItemTypeId, BaseItemDefinition>> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        this.definitions = definitions.ToDictionary();
    }

    public BaseItemDefinition Require(ItemTypeId type)
    {
        if (!definitions.TryGetValue(type, out var definition))
        {
            throw new InvalidOperationException(
                $"No base-item definition exists for item type {type.Value}.");
        }

        return definition;
    }

    /// <summary>The class masks of every definition, for RecalcClassStats.</summary>
    public ItemClassMaskCatalog ToClassMasks() =>
        new(definitions.Select(pair =>
            KeyValuePair.Create(pair.Key, pair.Value.ClassMask)));

    public bool TryGet(
        ItemTypeId type,
        out BaseItemDefinition definition) =>
        definitions.TryGetValue(type, out definition!);
}
