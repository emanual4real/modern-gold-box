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
    SpellCastSource? Source = null,
    bool Succeeded = true,
    bool RetryTargetSelection = false,
    bool Aborted = false,
    string? FailureReason = null,
    CombatPosition? TargetPosition = null,
    IReadOnlyList<CharacterId>? AreaTargets = null);
