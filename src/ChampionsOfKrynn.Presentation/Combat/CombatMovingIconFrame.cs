namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// One blit of charhlp.pas CombatAnimateMovingIcon: the moving icon drawn
/// at a view position, measured in thirds of a cell (BlitTileClipped's
/// 8-pixel units, 0 to 18 inside the 7x7 view), with the view origin it
/// was drawn over, then held for <see cref="DelayMilliseconds"/>.
/// </summary>
public sealed record CombatMovingIconFrame(
    int ViewOriginX,
    int ViewOriginY,
    int PixelX,
    int PixelY,
    byte Frame,
    int DelayMilliseconds);
