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
        TryGet(spell, out var profile)
            ? profile
            :
        throw new InvalidOperationException(
            $"Combat spell profile {spell.ChampionsNumber} is unavailable.");

    public bool TryGet(
        SpellId spell,
        out CombatSpellProfile profile) =>
        profiles.TryGetValue(spell, out profile!);
}
