using Krynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Items;

public static class KrynnItemNameParts
{
    private static readonly IReadOnlyList<string> Parts = KrynnItemWords.ForGame("Dust", "Disappearance", "Opening");

    public static string Get(byte id)
    {
        if (id == 0 || id > Parts.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(id),
                id,
                $"Item name component must be 1..{Parts.Count}.");
        }
        return Parts[id - 1];
    }
}
