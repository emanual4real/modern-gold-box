using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// A spell step that is still described by a
/// <see cref="SpellPresentationEvent"/> (the cast line, the caster's
/// facing, the spell flight, or a target message such as an effect's
/// AddEffectWithMessage text), placed in the ordered stream at the point
/// the source performs it so it interleaves with the spell's damage and
/// down events.
/// </summary>
public sealed record CombatSpellPresentationEvent(
    SpellPresentationEvent Presentation) : CombatEvent;
