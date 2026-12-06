namespace ChampionsOfKrynn.Presentation.Combat;

public sealed record CombatMissilePresentation(
    byte PictureId,
    ushort SoundCommand,
    byte FrameCount,
    double PaceSeconds,
    bool MirrorHorizontally = false);
