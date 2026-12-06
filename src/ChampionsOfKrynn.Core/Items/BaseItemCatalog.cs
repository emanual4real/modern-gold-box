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

    public bool TryGet(
        ItemTypeId type,
        out BaseItemDefinition definition) =>
        definitions.TryGetValue(type, out definition!);
}
