using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// One picture of a burst: its upper-left corner in thirds of a cell from
/// the view's, and which of the four pictures it is.
/// </summary>
public sealed record CombatFireBurstPicture(
    int ThirdX,
    int ThirdY,
    byte Half,
    bool Mirror);

/// <summary>
/// The burst of flames about an immolating creature: ring after ring of
/// pictures strewn round its cell, each ring staying as the next is drawn.
/// </summary>
// DECIDED (user, 2026-12-25, EH-12): CoK's EffImmolate (effhndlr.pas:
// 1278-1294) shows nothing; this is DKK's ScatterCombatIcon (charhlp.pas:
// 1808-1853, DKK) with radius 1, as DKK's effhndlr.pas:1394 calls it. DKK
// draws its slot 24, a burst of fire; CoK's slot 24 is the skull, so CoK's
// own burst picture, slot 23 (COMSPR 10 and 138), is drawn.
public sealed class CombatFireBurst
{
    public const byte IconSlot = CombatIconSlot.DamageFlash;

    // DKK draws a ring and goes on at once; each ring is held as long as in
    // the DKK port (CombatView.RingMilliseconds) so that it can be seen.
    public const double RingSeconds = 0.06;

    private const int Thirds = 3;
    private const int Rings = 1 * Thirds + 1;
    private const int Reach = CombatViewportState.ViewCenter * Thirds;

    private readonly IReadOnlyList<IReadOnlyList<CombatFireBurstPicture>> rings;

    private CombatFireBurst(IReadOnlyList<IReadOnlyList<CombatFireBurstPicture>> rings) =>
        this.rings = rings;

    public static double Seconds => Rings * RingSeconds;

    /// <param name="center">The creature's cell.</param>
    /// <param name="originX">The view's left column once centred on it.</param>
    /// <param name="originY">The view's top row once centred on it.</param>
    /// <param name="random">Drives the looks only, never the rules.</param>
    public static CombatFireBurst Plan(
        CombatPosition center,
        int originX,
        int originY,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var middleX = (center.X - originX) * Thirds;
        var middleY = (center.Y - originY) * Thirds;
        var rings = new List<IReadOnlyList<CombatFireBurstPicture>>();
        for (var ring = 1; ring <= Rings; ring++)
        {
            var pictures = new List<CombatFireBurstPicture>();
            for (var point = 0; point < ring * 2 - 1; point++)
            {
                var angle = random.Next(0, 359) * Math.PI / 180;
                var x = middleX + (int)(Math.Cos(angle) * ring);
                var y = middleY + (int)(Math.Sin(angle) * ring);
                if (x is < 0 or > Reach * 2 || y is < 0 or > Reach * 2)
                {
                    continue;
                }
                var pick = random.Next(0, 3);
                pictures.Add(new(x, y, (byte)(pick / 2), pick % 2 == 1));
            }
            rings.Add(pictures);
        }
        return new(rings);
    }

    /// <summary>The pictures on the view this long into the burst.</summary>
    public IEnumerable<CombatFireBurstPicture> PicturesAt(double elapsed) =>
        rings
            .Take(Math.Clamp((int)(elapsed / RingSeconds) + 1, 1, Rings))
            .SelectMany(ring => ring);
}
