using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>CoK's arena view: the shared one, with CoK's terrain and step sound.</summary>
/// <remarks>cbtmap.pas (CoK) draws each cell's own tile: its clouds and corpses are terrain tiles, with nothing drawn over them.</remarks>
public sealed class ChampionsCombatView(ICombatArt art) : CombatView<CombatantState>(art)
{
    protected override byte OutsideTerrain => 23;

    protected override ushort StepSound => KrynnSoundCommands.Step;

    // The port's Cloudkill cloud has a number past the source's table (decision MG-1).
    protected override bool HasTerrain(byte terrain, ICombatPolicy policy) =>
        terrain == ChampionsCombatPolicy.CloudkillTerrainId || base.HasTerrain(terrain, policy);

    protected override bool HasOverlay(byte terrain) => false;

    /// <summary>The start of a fight on screen: the game's tiles, each creature's icon and the frame are drawn.</summary>
    public void Show(
        IndexedCanvas canvas, ICombatScene<CombatantState> fight, IReadOnlyList<byte[]> tileSet, Func<CombatantState, IconImage[]> loadIcon,
        Action drawFrame)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(loadIcon);
        Open(canvas, fight, tileSet, slot => loadIcon(fight.Creatures[slot]), drawFrame);
    }
}
