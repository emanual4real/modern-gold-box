using Krynn.Core.Spells;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>Spell and effect names as the JSON saves write them.</summary>
public static class KrynnMagicNames
{
    private static readonly IReadOnlyDictionary<string, SpellKind> Spells =
        Enum.GetValues<SpellKind>().Concat(KrynnSpells.All).ToDictionary(Name);

    private static readonly IReadOnlyDictionary<string, EffectKind> Effects =
        Enum.GetValues<EffectKind>().ToDictionary(kind => kind.ToString());

    public static string Name(SpellId spell) => Name(spell.Kind);

    private static string Name(SpellKind kind) => KrynnSpells.NameOf(kind) ?? kind.ToString();

    public static string Name(EffectId effect) => effect.Kind.ToString();

    /// <exception cref="InvalidDataException">The name is not on the list.</exception>
    public static SpellId Spell(string? name) =>
        name is not null && Spells.TryGetValue(name, out var kind)
            ? new SpellId(kind)
            : throw new InvalidDataException($"'{name}' is not a spell.");

    /// <exception cref="InvalidDataException">The name is not on the list.</exception>
    public static EffectId Effect(string? name) =>
        name is not null && Effects.TryGetValue(name, out var kind)
            ? new EffectId(kind)
            : throw new InvalidDataException($"'{name}' is not an effect.");
}
