using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatSpellEffectApplication(
    CombatantState Target,
    bool Applied,
    bool Saved,
    EffectId Effect,
    ushort Duration,
    byte Strength,
    IReadOnlyList<SpellPresentationEvent>? PresentationEvents = null);
