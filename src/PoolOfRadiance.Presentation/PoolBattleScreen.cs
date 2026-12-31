using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Magic;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// A fight on screen (OVL10.PAS:StartBattle, RES12.PAS:DrawCombatScreen and OVL08.PAS:RunCombat), on the shared
/// <see cref="CombatView{TCreature}"/> and <see cref="CombatCuePlayer{TCreature}"/>.
/// </summary>
public sealed class PoolBattleScreen
{
    private const byte Black = 0, LightGreen = 10, DarkGray = 8, White = 15;
    private const double TurnStartMilliseconds = 120;

    private readonly PoolOfRadianceGraphics graphics;
    private readonly CanvasText text;
    // The screen is drawn here and copied out with the palette's swap.
    private IndexedCanvas work = null!;
    private PoolFightSession? session;
    private PoolCombatView? view;
    private PoolCombatControl? control;
    private CombatSpellList? spellList;
    private CombatPlayback<PoolCreature>? playback;

    /// <summary>Alt-X, the victory cheat, works only here.</summary>
    public bool DeveloperUnlocked { get; init; }

    /// <summary>Told each sound of the fight as its picture shows.</summary>
    public Action<ushort>? Sound { get; init; }

    /// <summary>No magic works where the fight is.</summary>
    public bool NoCasting { get; init; }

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

    /// <summary>
    /// View was chosen: the host shows this member's sheet and items over the fight, then calls <see cref="CloseView"/>.
    /// </summary>
    public PoolCharacter? ViewRequest { get; private set; }

    /// <summary>The member of <see cref="ViewRequest"/> may use an item now.</summary>
    public bool ViewMayUse { get; private set; }

    /// <summary>The fight's Use asked: the host opens the item list at once.</summary>
    public bool ViewItemsFirst { get; private set; }

    private int? usedItem;

    /// <summary>An item of the member's was chosen to be used, before <see cref="CloseView"/>.</summary>
    public void UseViewed(int item) => usedItem = item;

    /// <summary>The sheet is closed: the arena is drawn again and the turn goes on.</summary>
    public void CloseView(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (ViewRequest is not null && session is not null && view is not null)
        {
            ViewRequest = null;
            view.Draw(work, session.Fight);
            Present(canvas);
        }
    }

    private IEnumerable<bool> Sheet(PoolCharacter character, bool mayUse, Action<int> use, bool itemsFirst)
    {
        (ViewRequest, ViewMayUse, ViewItemsFirst, usedItem) = (character, mayUse, itemsFirst, null);
        while (ViewRequest is not null)
        {
            yield return true;
        }

        if (usedItem is { } item)
        {
            use(item);
        }
    }

    // OVL13.PAS:1318: a spell is picked on the full-screen list, by level, and the arena is drawn again after it.
    private IEnumerable<bool> SpellList(PoolCreature creature, string title, IEnumerable<byte> spells, Action<byte> picked)
    {
        List<byte> listed = [];
        var rows = PoolOfRadianceFrontEnd.SpellRows(spells, listed) ?? [];
        var chosen = -1;
        foreach (var wait in spellList!.Pick(
            work, creature.Member.Name, White, title, rows,
            row => chosen = row is { } index ? rows.Take(index).Count(line => !line.Heading) : -1))
        {
            yield return wait;
        }

        DrawFrame(work);
        view!.Draw(work, session!.Fight);
        view.DrawCursor(work, session.Fight, creature.X, creature.Y, 2);
        picked(chosen < 0 ? (byte)0 : PoolSpellCaster.Spell(listed[chosen]));
    }

    /// <summary>The list of spells to cast is up.</summary>
    public bool SpellListShown => spellList?.IsOpen ?? false;

    /// <summary>A menu, a list or a message of the player's turn waits for a key.</summary>
    public bool Waiting => (control?.Waiting ?? false) || (spellList?.IsOpen ?? false);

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

        if (spellList is { IsOpen: true })
        {
            spellList.PressKey(work, key, extended);
            Present(canvas);
        }
        else if (control.Waiting)
        {
            control.PressKey(work, key, extended);
            Present(canvas);
        }
        else if (key == ' ')
        {
            session.Release();
        }
        else if (key == (char)50)
        {
            // OVL09.PAS:655-667: Alt-M while the computer plays.
            // SOURCE DEFECT: OVL09.PAS:657-659 reads past an extended prefix without telling the keys apart, so a plain
            // '2' does the same.
            control.ToggleMagic(work);
            Present(canvas);
        }
    }

    /// <summary>A click on the player's menus or, while moving and aiming, on the arena.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (spellList is { IsOpen: true } && !Over)
        {
            spellList.PressClick(work, column, row);
            Present(canvas);
        }
        else if (control is { Waiting: true } && !Over)
        {
            control.PressClick(work, column, row);
            Present(canvas);
        }
    }

    /// <summary>Gives up the fight.</summary>
    public void Close() => session?.Dispose();

    /// <summary>Sets the fight up on the arena of where the party stands and draws it.</summary>
    /// <param name="ground">The dungeon map's square, or the square of the map of the land.</param>
    public void Show(
        IndexedCanvas canvas, BattleEvent battle, PoolBattleGround ground, MapFacing facing,
        BaseItemTable items, IRandom random, byte gameSpeed)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(ground);
        CombatArenaGrid arena;
        var placement = new PlacementSettings((GridDirection)(int)facing, battle.Distance);
        if (ground.Map is { } map)
        {
            var source = new GeoDungeonArenaSource(map);
            arena = PoolDungeonArena.Build(source, ground.Column, ground.Row, battle.ScriptBlock, random);
            placement = placement with { Map = source, PartyX = ground.Column, PartyY = ground.Row };
        }
        else
        {
            // With no map every side of the party's square is open (OVL10.PAS:801, 825).
            arena = PoolWildernessArena.Build(ground.LandBlock, ground.RuinsGone, battle.ScriptBlock, random);
        }
        var monsters = battle.Groups.SelectMany(group => group.Members).ToList();
        var setup = PoolBattleSetup.Create(battle.Party, monsters, arena, placement, battle.Morale, items);

        var settings = new PoolFightSettings(
            battle.PartyHitBonus, battle.MonsterHitBonus, battle.PartyMovementBonus, battle.SurpriseSides,
            (byte)Math.Min(battle.Morale, byte.MaxValue), (int)facing, ground.Map is not null, NoCasting);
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

        view = new(graphics.CombatArt) { Sound = Sound };
        var panel = new PartyRosterPanel(text);
        var cues = new PoolCombatCuePlayer(text, panel, view) { TextDelay = gameSpeed };
        control = new(text, panel, new HorizontalMenuView(text, new HorizontalMenu()), view, fight, gameSpeed);
        control.Attach(work);
        control.DeveloperUnlocked = DeveloperUnlocked;
        control.ViewSheet = (creature, mayUse, use) => Sheet((PoolCharacter)creature.Character, mayUse, use, itemsFirst: false);
        control.PickItem = (creature, mayUse, use) => Sheet((PoolCharacter)creature.Character, mayUse, use, itemsFirst: true);
        spellList = new(text, surface =>
        {
            surface.Clear();
            PoolOfRadianceFrame.Window(surface, graphics, 1, 1, 38, 22);
        });
        control.PickSpell = (creature, picked) => SpellList(
            creature, CastScreen.MemoryTitle,
            creature.Member.MemorizedSpells.Where(held => held.Spell > 0 && !held.Pending).Select(held => held.Spell), picked);
        control.PickScrollSpell = (creature, itemIndex, picked) => SpellList(
            creature, CastScreen.ScrollTitle,
            PoolItemUse.Spells(creature.Member, creature.Member.Items[itemIndex], items), picked);
        control.TextDelayChanged = delay =>
        {
            cues.TextDelay = delay;
            SpeedChanged?.Invoke(delay);
        };
        control.QuickFightMagic = session.Magic;
        session.Manual = control;
        session.ShowAsItHappens = true;
        Over = false;
        view.Show(
            work, fight, graphics.CombatTiles(ground.Map is null),
            slot =>
            {
                var character = (PoolCharacter)fight.Creatures[slot].Character;
                return pictures.TryGetValue(character, out var picture)
                    ? graphics.MonsterIcon(battle.TileSet, picture)
                    : graphics.FigureIcon(character);
            },
            () => DrawFrame(work));
        var played = session;
        var shownView = view;
        var manual = control;
        // The turn's creature whose cursor is still to be drawn over the arena.
        PoolCreature? begun = null;
        playback = new(shownView, cues, manual, fight, new FightFeed<PoolCreature>
        {
            Step = played.Step,
            Showing = () => played.Showing,
            TakeMoves = played.TakeSteps,
            TakeFlights = played.TakeFlights,
            TakeCues = played.TakeCues,
            TakeTurnCursor = () =>
            {
                var creature = played.TakeTurnCursor();
                // The player's own turn draws its panel (the shared control).
                if (creature is not null && !manual.InTurn)
                {
                    var character = (PoolCharacter)creature.Character;
                    CombatCreaturePanel.Print(work, text, panel, character, played.WeaponName(creature),
                        PoolCombatControl.PanelState(creature));
                    // A moment to see whose turn it is.
                    playback!.Hold(TurnStartMilliseconds);
                }
                begun = creature ?? begun;
                return creature;
            },
        })
        {
            // A turn with nothing to show is still seen.
            TurnMilliseconds = TurnStartMilliseconds,
            EndMilliseconds = 0,
            HurryInTurn = true,
            Stepped = () =>
            {
                if (!shownView.Stepping && !manual.InTurn && !manual.Waiting)
                {
                    shownView.Draw(work, fight);
                    // Drawing the arena takes the cursor off again (OVL08.PAS:136-153 draws it after).
                    if (begun is not null)
                    {
                        shownView.DrawCursor(work, fight, begun.X, begun.Y, 2);
                    }
                }
                begun = null;
            },
        };
        // OVL10.PAS:970: the line stays on row 24 until something is written there.
        text.DisplayString(work, 0, 24, CombatOpeningLine.Color, Black, CombatOpeningLine.Text);
        playback.Hold(gameSpeed * 100);
        Present(canvas);
    }

    /// <summary>Plays the fight on: the steps and messages of a turn, then the next turn.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (session is null || view is null || playback is null || Over)
        {
            return;
        }

        playback.Advance(work, elapsedMilliseconds);
        if (playback.Ended)
        {
            Over = true;
            view.Draw(work, session.Fight);
            CanvasText.ClearRect(work, 0, 23, 39, 24);
            // DECIDED (user, 2026-12-29): OVL03.PAS:1218-1219 goes straight from the fight to its result (EndBattle); the port waits for a key.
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

/// <summary>Where a fight is: a square of a dungeon map, or, with no map, a square of the map of the land.</summary>
public sealed record PoolBattleGround(GeoMap? Map, int Column = 0, int Row = 0, byte LandBlock = 0, bool RuinsGone = false);

/// <summary>The shared message player, for Pool of Radiance's characters.</summary>
public sealed class PoolCombatCuePlayer(CanvasText text, PartyRosterPanel panel, PoolCombatView view)
    : CombatCuePlayer<PoolCreature>(text, panel, view)
{
    // RES12.PAS:1314-1317.
    protected override ushort EffectSound => PoolSounds.Affect;

    protected override ushort DamageSound => PoolSounds.Damage;

    protected override IPartyMember Member(PoolCreature creature) => (PoolCharacter)creature.Character;
}

/// <summary>Pool of Radiance's arena view: the shared one.</summary>
/// <remarks>OVL31.PAS draws each cell's own picture: clouds and bodies are terrain, with nothing drawn over them.</remarks>
public sealed class PoolCombatView(ICombatArt art) : CombatView<PoolCreature>(art)
{
    // The plain ground; a cell without terrain does not come up inside the arena.
    protected override byte OutsideTerrain => 23;

    // OVL13.PAS:393.
    protected override ushort StepSound => PoolSounds.Step;

    // RES03.PAS:SetSoundDriverIdle stops a held sound as its animation ends.
    protected override ushort QuietSound => PoolSounds.Quiet;

    protected override bool HasOverlay(byte terrain) => false;

    public void Show(
        IndexedCanvas canvas, ICombatScene<PoolCreature> fight, IReadOnlyList<byte[]> tileSet, Func<int, IconImage[]> loadIcon,
        Action drawFrame) => Open(canvas, fight, tileSet, loadIcon, drawFrame);
}
