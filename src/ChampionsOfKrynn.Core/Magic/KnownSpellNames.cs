namespace ChampionsOfKrynn.Core.Magic;

public static class KnownSpellNames
{
    public static string? Get(SpellId id)
    {
        if (id.ChampionsNumber is < 1 or > 107)
        {
            return null;
        }

        var name = KnownSpellDefinitions.All[id.ChampionsNumber - 1].Name;
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }
}
