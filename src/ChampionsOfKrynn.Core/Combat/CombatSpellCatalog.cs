using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellCatalog
{
    private readonly IReadOnlyDictionary<SpellId, CombatSpellProfile> profiles;

    public CombatSpellCatalog(IEnumerable<CombatSpellProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        this.profiles = profiles.ToDictionary(profile => profile.Spell);
    }

    public CombatSpellProfile Get(SpellId spell) =>
        profiles.GetValueOrDefault(spell) ??
        throw new InvalidOperationException(
            $"Combat spell profile {spell.Value} is unavailable.");
}
