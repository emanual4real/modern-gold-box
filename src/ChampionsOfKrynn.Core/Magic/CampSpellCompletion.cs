using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record CampSpellCompletion(
    CharacterId Character,
    SpellId Spell,
    bool Scribed);
