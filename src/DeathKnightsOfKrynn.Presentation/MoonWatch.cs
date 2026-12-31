using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// gametime.pas:ClockDisplay (28-57) draws a moon's symbol into the top border as its phase changes. Time passes in several places, so
/// the host shows this the phases once in each update, and it redraws the three junctions when any has changed.
/// </summary>
public sealed class MoonWatch(DkkFrames frames)
{
    private int[]? shown;

    /// <param name="canvas">The screen, with whatever border is on it.</param>
    /// <param name="moonPhases">The three phases now.</param>
    // The first phases seen are only remembered: the frame that was drawn already shows them.
    public void Update(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        ArgumentNullException.ThrowIfNull(moonPhases);
        if (shown is not null && !shown.SequenceEqual(moonPhases))
        {
            frames.DrawMoons(canvas, moonPhases);
        }
        shown = [.. moonPhases];
    }
}
