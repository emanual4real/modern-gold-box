using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// A CombatAnimateMovingIcon flight (charhlp.pas:1048-1243) from one
/// arena cell to another: cbtacts.pas:1353-1411 AnimateMissile for
/// a weapon, magic.pas:956-964 for a spell (picture 18, 4 frames, pace 30).
/// The renderer plans its blits with <see cref="CombatMovingIconAnimation"/>
/// when the step starts, from the view as it then stands, and holds the
/// step for the plan's length.
/// </summary>
public sealed record CombatMissileFlight(
    CombatPosition From,
    CombatPosition To,
    byte PictureId,
    byte FrameCount,
    byte PaceMilliseconds,
    bool MirrorHorizontally = false,
    byte Half = 0);
