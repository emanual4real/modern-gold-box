using Krynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Items;

/// <summary>gdconsts.pas (DKK) 1292-1308: itemNameParts[1..125], the words an item's three name ids pick.</summary>
public static class ItemNameParts
{
    private static readonly IReadOnlyList<string> Parts =
        KrynnItemWords.ForGame("Elixir Of Youth", "Eyes Of Charming", "Olin's", "Blank", "Item");

    /// <summary>The word of a name id, 1..125. Id 0 means no word.</summary>
    public static string Of(int id) => id >= 1 && id <= Parts.Count ? Parts[id - 1] : "";
}
