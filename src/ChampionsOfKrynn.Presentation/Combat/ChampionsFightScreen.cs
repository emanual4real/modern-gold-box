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
    private const double StepMilliseconds = 250;
    private const double PoseMilliseconds = 100;
    private const double EndMilliseconds = 1000;

    private readonly ChampionsFightSession session;
    private readonly ChampionsFightScreenSetup setup;
    private readonly IndexedCanvas canvas;
    private readonly ChampionsCombatArt art;
    private readonly ChampionsCombatView view;
    private readonly ChampionsCombatCuePlayer cues;
    private readonly Queue<ModernGoldBox.Core.Combat.FlightPath> flights = new();
    private readonly ChampionsFightSpellList spellList;
    private double timer;
    private double poseTimer;
    private bool ending;
    private bool ended;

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
    public bool Finished => ended;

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

    // The fight stops after each thing to be shown, so only one of these has something to play at a time.
    public void Advance(double milliseconds)
    {
        if (ended)
        {
            return;
        }

        Control.Advance(canvas, milliseconds);
        if (view.Stepping)
        {
            view.AdvanceSteps(canvas, session, milliseconds);
            return;
        }

        if (poseTimer > 0)
        {
            // cbtacts.pas:912: the attacker's second pose is seen before the attack goes on.
            poseTimer -= milliseconds;
            return;
        }

        if (view.Flying)
        {
            if (!view.AdvanceFlight(canvas, session, milliseconds))
            {
                view.Draw(canvas, session);
            }

            return;
        }

        if (flights.TryDequeue(out var flight))
        {
            view.BeginFlight(canvas, session, flight);
            return;
        }

        if (cues.Busy)
        {
            cues.Advance(canvas, session, milliseconds);
            return;
        }

        if (Control.Announcing || Control.Noticing)
        {
            return;
        }

        timer += milliseconds;
        if (ending)
        {
            ended = timer >= EndMilliseconds;
            return;
        }

        // The source waits between turns only; inside one it goes straight on, so the player's keys are answered at once.
        if (!session.Showing && !Control.InTurn && timer < StepMilliseconds)
        {
            return;
        }

        timer = 0;
        var more = session.Step();
        ShowWhatHappened();
        if (!more)
        {
            ending = true;
            // After "no" to "continue battle?" there is no wait.
            if (Control.EndedByPlayer)
            {
                timer = EndMilliseconds;
            }
        }
    }

    public void Dispose() => session.Dispose();

    private void ShowWhatHappened()
    {
        // combat.pas:204-208: the turn's creature wears the cursor until the view is drawn again.
        if (session.TakeTurnCursor() is { } shown && !Control.InTurn)
        {
            view.DrawCursor(canvas, session, shown.X, shown.Y, 2);
        }

        view.QueueSteps(session.TakeMoves());
        var posed = session.TakePoses();
        if (posed.Count > 0)
        {
            view.Posed = [.. view.Posed, .. posed];
            view.Draw(canvas, session);
            poseTimer = PoseMilliseconds;
        }

        foreach (var flight in session.TakeFlights())
        {
            if (ChampionsFlightPaths.For(flight) is { } path)
            {
                flights.Enqueue(path);
            }
        }

        cues.Queue(session.TakeCues());
    }
}
