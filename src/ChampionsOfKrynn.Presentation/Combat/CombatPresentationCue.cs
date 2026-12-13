using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed record CombatPresentationCue(
    CharacterId? AnimationActor,
    CharacterId? Target,
    ushort? SoundCommand,
    bool TargetDowned = false,
    bool Projectile = false,
    byte? ProjectilePictureId = null,
    byte ProjectileFrameCount = 0,
    byte ProjectilePaceMilliseconds = 0,
    bool ProjectileMirrorHorizontally = false,
    bool AttackFrame = false);
