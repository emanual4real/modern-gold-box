using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatSpellCastOutcome(
    SpellId Spell,
    CharacterId Caster,
    CharacterId Target,
    bool Delayed,
    bool Completed,
    IReadOnlyList<SpellPresentationEvent>? PresentationEvents = null,
    SpellCastSource? Source = null);
