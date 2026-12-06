using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed record CombatPresentationCue(
    CharacterId? AnimationActor,
    ushort? SoundCommand);
