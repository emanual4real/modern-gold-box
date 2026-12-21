namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Which half of an icon (0 or 1, COMSPR picture or picture + 128) and
/// which mirroring a moving-icon frame draws.
/// </summary>
public static class CombatMovingIconFacing
{
    /// <summary>
    /// A four-frame sheet comes from charhlp.pas:1040-1046
    /// BuildIconFacings: half 0 straight, half 0 mirrored, half 1 mirrored,
    /// half 1 straight. A two-frame sheet (cbtacts.pas:1393-1406) holds
    /// half 0 then half 1, and a one-frame sheet (lines 1367-1374) the
    /// half chosen for the direction of flight, both mirrored as
    /// AnimateMissile copied them.
    /// </summary>
    public static (byte Half, bool Mirror) Resolve(
        byte frameCount,
        byte frame,
        bool mirror,
        byte half = 0)
    {
        if (frameCount == 4)
        {
            var index = frame % 4;
            return ((byte)(index / 2), index is 1 or 2);
        }
        return (frameCount == 1 ? half : (byte)(frame % 2), mirror);
    }
}
