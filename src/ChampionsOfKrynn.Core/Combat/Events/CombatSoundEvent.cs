namespace ChampionsOfKrynn.Core.Combat.Events;

public sealed record CombatSoundEvent(CombatSoundCue Cue) : CombatEvent;
