namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The zone values charhlp.pas:PrintPositionAndTime reads when ECL CLEAR
/// BOX runs (eclvm.pas:EclClearBox, lines 1617-1630). They are captured
/// then because a script may change them before it stops: the outpost
/// sets VIEW_3D only around its CLEAR BOX.
/// </summary>
public sealed record EclClearBoxState(
    bool View3D,
    byte FacingOffset,
    bool AreaLocked,
    bool Searching);
