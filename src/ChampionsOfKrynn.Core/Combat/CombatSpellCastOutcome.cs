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
    IReadOnlyList<CharacterId>? AreaTargets = null,
    // The player's answer to Fire Shield's menus (magic.pas:2177-2201);
    // null lets a quick-fight caster flip the coin (line 2180).
    FireShieldChoice? FireShieldChoice = null);
