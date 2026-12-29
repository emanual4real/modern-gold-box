using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// A fight on screen (OVL10.PAS:StartBattle, RES12.PAS:DrawCombatScreen and OVL08.PAS:RunCombat), on the shared
/// <see cref="CombatView{TCreature}"/> and <see cref="CombatCuePlayer{TCreature}"/>.
/// </summary>
public sealed class PoolBattleScreen
{
    private const byte Black = 0, LightGreen = 10, DarkGray = 8;

    // A turn with nothing to show is still seen.
    private const double TurnMilliseconds = 120;

    private readonly PoolOfRadianceGraphics graphics;
    private readonly CanvasText text;
    // The screen is drawn here and copied out with the palette's swap.
    private IndexedCanvas work = null!;
    private PoolFightSession? session;
    private PoolCombatView? view;
    private PoolCombatCuePlayer? cues;
    private PoolCombatControl? control;
    private double rest;

    public PoolBattleScreen(PoolOfRadianceGraphics graphics, CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);
        this.graphics = graphics;
        this.text = text;
    }

    /// <summary>The fight is over and what it showed has been seen.</summary>
    public bool Over { get; private set; }

    public PoolFight? Fight => session?.Fight;

    /// <summary>A menu or a message of the player's turn waits for a key.</summary>
    public bool Waiting => control?.Waiting ?? false;

    /// <summary>Told the new game speed when the Speed command changes it.</summary>
    public Action<byte>? SpeedChanged { get; set; }

    /// <summary>
    /// A key: a choice of the player's menus; while the computer plays, the space bar takes the party back.
    /// </summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (session is null || control is null || Over)
        {
            return;
        }

        if (control.Waiting)
        {
            control.PressKey(work, key, extended);
            Present(canvas);
        }
        else if (key == ' ')
        {
            session.Release();
        }
    }

    /// <summary>A click on the player's menus or, while moving and aiming, on the arena.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (control is { Waiting: true } && !Over)
        {
            control.PressClick(work, column, row);
            Present(canvas);
        }
    }

    /// <summary>Gives up the fight.</summary>
    public void Close() => session?.Dispose();

    /// <summary>Sets the fight up on the dungeon map the party stands on and draws it.</summary>
    public void Show(
        IndexedCanvas canvas, BattleEvent battle, GeoMap map, int partyX, int partyY, MapFacing facing,
        BaseItemTable items, IRandom random, byte gameSpeed)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(battle);
        var source = new GeoDungeonArenaSource(map);
        var arena = PoolDungeonArena.Build(source, partyX, partyY, battle.ScriptBlock, random);
        var placement = new PlacementSettings(
            (GridDirection)(int)facing, battle.Distance, Map: source, PartyX: partyX, PartyY: partyY);
        var monsters = battle.Groups.SelectMany(group => group.Members).ToList();
        var setup = PoolBattleSetup.Create(battle.Party, monsters, arena, placement, battle.Morale, items);

        var settings = new PoolFightSettings(
            battle.PartyHitBonus, battle.MonsterHitBonus, battle.PartyMovementBonus, battle.SurpriseSides,
            (byte)Math.Min(battle.Morale, byte.MaxValue), (int)facing);
        session = new(setup, [.. battle.Party], settings, items, random);
        work = new(canvas.Width, canvas.Height);
        var fight = session.Fight;
        var pictures = new Dictionary<ICombatCharacter, byte>();
        foreach (var group in battle.Groups)
        {
            foreach (var monster in group.Members)
            {
                pictures[monster] = group.Picture;
            }
        }

        view = new(graphics.CombatArt);
        var panel = new PartyRosterPanel(text);
        cues = new(text, panel, view) { TextDelay = gameSpeed };
        control = new(text, panel, new HorizontalMenuView(text, new HorizontalMenu()), view, fight, gameSpeed);
        control.Attach(work);
        control.TextDelayChanged = delay =>
        {
            cues.TextDelay = delay;
            SpeedChanged?.Invoke(delay);
        };
        session.Manual = control;
        session.ShowAsItHappens = true;
        Over = false;
        rest = gameSpeed * 100;
        view.Show(
            work, fight, graphics.CombatTiles(),
            slot =>
            {
                var character = (PoolCharacter)fight.Creatures[slot].Character;
                return pictures.TryGetValue(character, out var picture)
                    ? graphics.MonsterIcon(battle.TileSet, picture)
                    : graphics.FigureIcon(character);
            },
            () => DrawFrame(work));
        Present(canvas);
    }

    /// <summary>Plays the fight on: the steps and messages of a turn, then the next turn.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (session is null || view is null || cues is null || control is null || Over)
        {
            return;
        }

        var fight = session.Fight;
        if (view.Stepping)
        {
            view.AdvanceSteps(work, fight, elapsedMilliseconds);
        }
        else if (cues.Busy)
        {
            cues.Advance(work, fight, elapsedMilliseconds);
        }
        else if (control.Waiting)
        {
            control.Advance(work, elapsedMilliseconds);
            if (control.Waiting)
            {
                Present(canvas);
                return;
            }
        }
        else if (!session.Showing && (rest -= elapsedMilliseconds) > 0)
        {
            return;
        }
        else if (session.Step())
        {
            // The source waits between turns only; inside one it goes straight on.
            rest = session.Showing || control.InTurn ? 0 : TurnMilliseconds;
            view.QueueSteps(session.TakeSteps());
            cues.Queue(session.TakeCues());
            if (!view.Stepping && !control.InTurn && !control.Waiting)
            {
                view.Draw(work, fight);
            }
        }
        else
        {
            Over = true;
            view.Draw(work, fight);
            CanvasText.ClearRect(work, 0, 23, 39, 24);
            // PORT DEFECT: OVL03.PAS:1218-1219 goes straight from the fight to its result (EndBattle); the port waits for a key.
            text.DisplayString(work, 0, 24, LightGreen, Black, "The fight is over. Press a key.");
        }

        Present(canvas);
    }

    private void DrawFrame(IndexedCanvas canvas)
    {
        canvas.Clear();
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 21, 21);
        PoolOfRadianceFrame.Window(canvas, graphics, 23, 1, 38, 21);
    }

    // OVL31.PAS:90-100, SwapPaletteColors0And8: on this screen color 0 shows dark gray and color 8 black.
    private void Present(IndexedCanvas canvas)
    {
        for (var index = 0; index < work.Pixels.Length; index++)
        {
            canvas.Pixels[index] = work.Pixels[index] switch { Black => DarkGray, DarkGray => Black, var color => color };
        }
    }
}

/// <summary>The shared message player, for Pool of Radiance's characters.</summary>
// Unimplemented: the combat sounds.
public sealed class PoolCombatCuePlayer(CanvasText text, PartyRosterPanel panel, PoolCombatView view)
    : CombatCuePlayer<CombatCreature>(text, panel, view)
{
    protected override ushort EffectSound => 0;

    protected override ushort DamageSound => 0;

    protected override IPartyMember Member(CombatCreature creature) => (PoolCharacter)creature.Character;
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
