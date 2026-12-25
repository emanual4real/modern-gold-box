using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtacts.pas:347-355: a defender out of play after the damage prints
/// "goes down", then "and is Dying" for Dying or "is killed" for Dead,
/// Stoned or Gone. <paramref name="Status"/> is the status at that point,
/// before the hit-point-zero effects run.
/// </summary>
public sealed record CombatGoesDownEvent(
    CharacterId Creature,
    CreatureStatus Status) : CombatEvent;
