using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;

namespace ModernGoldBox.App;

public static class ItemsCatalogLoader
{
    public static BaseItemCatalog Load(string path) =>
        new BaseItemCatalogReader().Read(path);
}
