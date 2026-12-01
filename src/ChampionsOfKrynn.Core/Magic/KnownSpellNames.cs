namespace ChampionsOfKrynn.Core.Magic;

public static class KnownSpellNames
{
    public static string? Get(SpellId id)
    {
        if (id.Value is < 1 or > 107)
        {
            return null;
        }

        var name = KnownSpellDefinitions.All[id.Value - 1].Name;
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }
}
