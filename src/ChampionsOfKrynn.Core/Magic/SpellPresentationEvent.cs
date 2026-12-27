using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellPresentationEvent(
    SpellPresentationEventKind Kind,
    CharacterId Caster,
    SpellId Spell,
    CharacterId? Target = null,
    string? Text = null,
    CombatPosition? Origin = null,
    CombatPosition? Destination = null,
    byte IconFacing = 0,
    bool EffectAnimation = false,
    int BurstRadius = 0);
