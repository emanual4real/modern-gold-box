namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// combatst.pas:CombatStart, lines 829-830: ClearBottomLine, then
/// TextRend.pauseOnly, <c>Delay(gameDelay * 100)</c> (textrend.pas,
/// lines 514-517). The screen before the battle stays up, with row 24
/// blank, until the pause ends and combat is set up.
/// </summary>
public sealed class CombatStartPause
{
    // Frame times are doubles: a leftover below a microsecond is rounding.
    private const double Tolerance = 1e-6;

    private double remaining;

    /// <summary>True from <see cref="Begin"/> until the pause has run out.</summary>
    public bool Active { get; private set; }

    /// <summary>pauseOnly's length: gameDelay tenths of a second.</summary>
    public static double Seconds(byte gameDelay) => gameDelay * 0.1;

    public void Begin(byte gameDelay)
    {
        remaining = Seconds(gameDelay);
        Active = true;
    }

    /// <summary>
    /// Counts <paramref name="seconds"/> off the pause. Returns true once
    /// it has run out, when combat setup goes on; the pause is then over.
    /// </summary>
    public bool Advance(double seconds)
    {
        if (!Active)
        {
            return false;
        }
        remaining -= seconds;
        if (remaining > Tolerance)
        {
            return false;
        }
        Active = false;
        remaining = 0;
        return true;
    }

    public void Reset()
    {
        Active = false;
        remaining = 0;
    }
}
