namespace ChampionsOfKrynn.Presentation.Combat;

public sealed record CombatMissilePresentation(
    byte PictureId,
    ushort SoundCommand,
    byte FrameCount,
    byte PaceMilliseconds,
    bool MirrorHorizontally = false,
    byte Half = 0);
