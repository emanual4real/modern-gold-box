using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// fxengine.pas:1013-1019 InflictNonWeaponDamage: a creature out of play
/// after the damage prints "Goes Down", "Goes Down, and is Dying" for
/// Dying, or "is killed" for Dead, Stoned or Gone, at curRow + 1 without
/// a pause. <paramref name="Status"/> is the status at that point, before
/// the hit-point-zero effects run. CreatureDowned or PauseOnly
/// (lines 1023-1028) and ClearMessageWindow (line 1031) follow as their
/// own events.
/// </summary>
public sealed record CombatNonWeaponGoesDownEvent(
    CharacterId Creature,
    CreatureStatus Status) : CombatEvent;
