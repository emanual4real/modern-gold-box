using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>What the game around a fight gives its screen.</summary>
public sealed record ChampionsFightScreenSetup
{
    public required ChampionsCombatPictures Pictures { get; init; }

    /// <summary>The fight is on the overland map, which has its own tiles.</summary>
    public bool Wilderness { get; init; }

    /// <summary>The CPIC picture of a creature that is drawn from one.</summary>
    public required Func<CombatantState, byte> MonsterPicture { get; init; }

    /// <summary>charhlp.pas:DisplayCombatInterface's frame round the view and the panel.</summary>
    public required Action<IndexedCanvas> DrawCombatFrame { get; init; }

    /// <summary>The frame of the full-screen spell lists (border.pas:DrawTitleInset).</summary>
    public Action<IndexedCanvas> DrawListFrame { get; init; } = _ => { };

    public BaseItemCatalog? BaseItems { get; init; }

    /// <summary>The window of the leadership announcement.</summary>
    public required Action<IndexedCanvas> DrawWindow { get; init; }

    /// <summary>GDVars.textDelay.</summary>
    public byte TextDelay { get; init; } = 4;

    public Action<ushort>? Sound { get; init; }
}

/// <summary>
/// A CoK fight on screen (combat.pas:CombatMain) over the shared screens: the fight is stepped, what happened is shown, and the player's
/// keys go to the combat menu. It never blocks: the host calls <see cref="Advance"/> with the time that has passed and draws the canvas.
/// </summary>
public sealed class ChampionsFightScreen : IDisposable
{
    private readonly ChampionsFightSession session;
    private readonly ChampionsFightScreenSetup setup;
    private readonly IndexedCanvas canvas;
    private readonly ChampionsCombatArt art;
    private readonly ChampionsCombatView view;
    private readonly ChampionsCombatCuePlayer cues;
    private readonly CombatPlayback<CombatantState> playback;
    private readonly ChampionsFightSpellList spellList;

    public ChampionsFightScreen(
        ChampionsFightSession session, ChampionsFightScreenSetup setup, IndexedCanvas canvas, CanvasText text, PartyRosterPanel panel)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        this.setup = setup ?? throw new ArgumentNullException(nameof(setup));
        this.canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        art = new(setup.Pictures);
        view = new(art) { Sound = setup.Sound };
        Control = new(text, panel, new HorizontalMenuView(text, new HorizontalMenu()), view, session, setup.TextDelay);
        cues = new(text, panel, view) { TextDelay = setup.TextDelay };
        Control.Attach(canvas);
        Control.QuickFightMagic = session.Ai.Magic;
        session.Ai.ItemName = (creature, index) =>
            ChampionsOfKrynn.Formats.Items.ItemDisplayNameService.Format(creature.Character.Inventory[index]);
        Control.TextDelayChanged = delay => cues.TextDelay = delay;
        Control.AnnouncementClosed = Open;
        session.ShowAsItHappens = true;
        spellList = new(text, setup.BaseItems, setup.DrawListFrame);
        Control.PickSpell = (creature, picked) => SpellList(creature, null, picked);
        Control.PickScrollSpell = (creature, item, picked) => SpellList(creature, creature.Character.Inventory[item], picked);
        session.Services.ManualTurn = creature => Control.Turn(creature, session.Actions);
        session.Services.ContinueBattle = Control.ContinueBattle;
        session.Services.ShowAging = Control.ShowAging;
        session.Actions.ItemName = item => ItemDisplayNameService.Format(item);
        playback = new(view, cues, Control, session, new FightFeed<CombatantState>
        {
            Step = session.Step,
            Showing = () => session.Showing,
            Commands = session.Actions,
            TakeTurnCursor = session.TakeTurnCursor,
            TakeMoves = session.TakeMoves,
            TakePoses = session.TakePoses,
            TakeFlights = () => [.. session.TakeFlights().Select(ChampionsFlightPaths.For).OfType<ModernGoldBox.Core.Combat.FlightPath>()],
            TakeCues = session.TakeCues,
        })
        {
            HurryInTurn = true,
        };

        // Preparing the fight puts the view on the party, so it comes before the screen is first drawn.
        session.Services.PrepareFight();
        Open();
        // combat.pas:81 (DKK, decision CB-9): the leaders are announced before the fight starts.
        if (session.Services.Leadership.Count > 0)
        {
            var (leader, led) = session.Services.Leadership[0];
            Control.Announce(canvas, leader.Character.Identity.Name, led.Character.Identity.Name, setup.DrawWindow);
        }
    }

    /// <summary>The combat menus; the host gives them its character sheet, item list and spell lists.</summary>
    public ChampionsCombatControl Control { get; }

    /// <summary>The fight is over and its last picture has been seen.</summary>
    public bool Finished => playback.Ended;

    /// <summary>Draws the combat screen again, after the host's own screens.</summary>
    public void Open() =>
        view.Show(
            canvas, session, art.LoadTiles(setup.Wilderness), creature => art.LoadIcon(creature, setup.MonsterPicture(creature)),
            () => setup.DrawCombatFrame(canvas));

    // cbtacts.pas:CastSpellCombat (1206-1218) and viewchar.pas:UseItem: the list takes the screen, then the fight is drawn again.
    private IEnumerable<bool> SpellList(CombatantState caster, Item? scroll, Action<byte> picked)
    {
        foreach (var wait in spellList.Pick(canvas, caster, scroll, picked))
        {
            yield return wait;
        }

        Open();
        view.DrawCursor(canvas, session, caster.X, caster.Y, 3, caster.IconSize);
    }

    public void PressKey(char key, bool extended)
    {
        if (spellList.IsOpen)
        {
            spellList.PressKey(canvas, key, extended);
            return;
        }

        // combatai.pas:503-514: while the computer plays, the space bar takes the party back and Alt-M turns its magic on or off.
        if (!Control.InTurn && !Control.Waiting)
        {
            if (key == ' ')
            {
                session.Fight.State.ReleaseRequested = true;
            }
            else if (key == (char)50)
            {
                Control.ToggleMagic(canvas);
            }

            return;
        }

        Control.PressKey(canvas, key, extended);
    }

    public void PressClick(int column, int row)
    {
        if (spellList.IsOpen)
        {
            spellList.PressClick(canvas, column, row);
        }
        else
        {
            Control.PressClick(canvas, column, row);
        }
    }

    public void Advance(double milliseconds) => playback.Advance(canvas, milliseconds);

    public void Dispose() => session.Dispose();
}
