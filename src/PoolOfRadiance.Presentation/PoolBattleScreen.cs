using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// The start of a fight on screen (OVL10.PAS:StartBattle and RES12.PAS:DrawCombatScreen): the arena with both sides on it,
/// on the shared <see cref="CombatView{TCreature}"/>.
/// </summary>
// Unimplemented: the fight itself (phase 4), so there is no status pane, cursor or turn.
public sealed class PoolBattleScreen
{
    private const byte Black = 0, LightGreen = 10, DarkGray = 8;

    private readonly PoolOfRadianceGraphics graphics;
    private readonly CanvasText text;

    public PoolBattleScreen(PoolOfRadianceGraphics graphics, CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);
        this.graphics = graphics;
        this.text = text;
    }

    /// <summary>Sets the fight up on the dungeon map the party stands on and draws it.</summary>
    public PoolFight Show(
        IndexedCanvas canvas, BattleEvent battle, GeoMap map, int partyX, int partyY, MapFacing facing,
        BaseItemTable items, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(battle);
        var source = new GeoDungeonArenaSource(map);
        var arena = PoolDungeonArena.Build(source, partyX, partyY, battle.ScriptBlock, random);
        var placement = new PlacementSettings(
            (GridDirection)(int)facing, battle.Distance, Map: source, PartyX: partyX, PartyY: partyY);
        var monsters = battle.Groups.SelectMany(group => group.Members).ToList();
        var setup = PoolBattleSetup.Create(battle.Party, monsters, arena, placement, battle.Morale, items);

        var fight = new PoolFight(setup, [.. battle.Party]);
        var pictures = new Dictionary<ICombatCharacter, byte>();
        foreach (var group in battle.Groups)
        {
            foreach (var monster in group.Members)
            {
                pictures[monster] = group.Picture;
            }
        }

        var view = new PoolCombatView(new PoolCombatArt());
        view.Show(
            canvas, fight, graphics.CombatTiles(),
            slot =>
            {
                var character = (PoolCharacter)fight.Creatures[slot].Character;
                return pictures.TryGetValue(character, out var picture)
                    ? graphics.MonsterIcon(battle.TileSet, picture)
                    : graphics.FigureIcon(character);
            },
            () => DrawFrame(canvas));
        return fight;
    }

    private void DrawFrame(IndexedCanvas canvas)
    {
        canvas.Clear();
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 21, 21);
        PoolOfRadianceFrame.Window(canvas, graphics, 23, 1, 38, 21);
        text.DisplayString(canvas, 0, 24, LightGreen, Black, "Fights are not ported. Press a key.");
        // OVL31.PAS:90-100, SwapPaletteColors0And8: on this screen color 0 shows dark gray and color 8 black.
        for (var index = 0; index < canvas.Pixels.Length; index++)
        {
            canvas.Pixels[index] = canvas.Pixels[index] switch { Black => DarkGray, DarkGray => Black, var color => color };
        }
    }
}

/// <summary>Pool of Radiance's arena view: the shared one.</summary>
/// <remarks>OVL31.PAS draws each cell's own picture: clouds and bodies are terrain, with nothing drawn over them.</remarks>
public sealed class PoolCombatView(ICombatArt art) : CombatView<CombatCreature>(art)
{
    // The plain ground; a cell without terrain does not come up inside the arena.
    protected override byte OutsideTerrain => 23;

    // Unimplemented: the combat sounds.
    protected override ushort StepSound => 0;

    protected override bool HasOverlay(byte terrain) => false;

    public void Show(
        IndexedCanvas canvas, ICombatScene<CombatCreature> fight, IReadOnlyList<byte[]> tileSet, Func<int, IconImage[]> loadIcon,
        Action drawFrame) => Open(canvas, fight, tileSet, loadIcon, drawFrame);
}

/// <summary>The pictures of attacks and spells.</summary>
// Unimplemented: COMSPR's animations (phase 4).
public sealed class PoolCombatArt : ICombatArt
{
    public IconImage? LoadCombatPose(byte cell, byte half) => null;

    public IconImage? LoadCombatOverlay(byte code) => null;
}
