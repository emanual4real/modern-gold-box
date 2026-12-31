using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Presentation;

/// <summary>Where a playback gets a fight's turns and what each of them showed.</summary>
public sealed record FightFeed<TCreature>
    where TCreature : CombatCreature
{
    /// <summary>Plays to the next stop; false once the fight is over (<see cref="SteppedFight.Step"/>).</summary>
    public required Func<bool> Step { get; init; }

    /// <summary>The last stop was in the middle of a turn (<see cref="SteppedFight.Showing"/>).</summary>
    public required Func<bool> Showing { get; init; }

    /// <summary>The steps made since the last call.</summary>
    public required Func<IReadOnlyList<MoveStep<TCreature>>> TakeMoves { get; init; }

    /// <summary>The messages made since the last call.</summary>
    public required Func<IReadOnlyList<CombatCue<TCreature>>> TakeCues { get; init; }

    /// <summary>The creatures that took their second pose since the last call.</summary>
    public Func<IReadOnlyList<TCreature>> TakePoses { get; init; } = () => [];

    /// <summary>The missiles that flew since the last call.</summary>
    public Func<IReadOnlyList<FlightPath>> TakeFlights { get; init; } = () => [];

    /// <summary>
    /// What the panel on the right asks about a creature. With it, the panel shows the creature of each shown turn that is not the
    /// player's (combat.pas:CreatureAction, CoK 210, DKK 256); without it the host draws that panel itself.
    /// </summary>
    public ICombatCommands<TCreature>? Commands { get; init; }

    /// <summary>The creature whose shown turn began since the last call, or null.</summary>
    public Func<TCreature?> TakeTurnCursor { get; init; } = () => null;
}

/// <summary>
/// Plays a fight on its screen (combat.pas:CombatMain): each stop of the fight shows its steps, pose, missiles and messages before the
/// next is asked for. It never blocks: the host calls <see cref="Advance"/> with the time that has passed.
/// </summary>
public sealed class CombatPlayback<TCreature>(
    CombatView<TCreature> view, CombatCuePlayer<TCreature> cues, CombatControl<TCreature>? control, ICombatScene<TCreature> scene,
    FightFeed<TCreature> feed)
    where TCreature : CombatCreature
{
    // cbtacts.pas:912, Delay(100): the attacker's second pose is seen before the attack goes on.
    private const double PoseMilliseconds = 100;

    private readonly Queue<FlightPath> flights = new();
    private double timer;
    private double poseTimer;
    private double hold;
    private bool ending;

    /// <summary>The wait between turns; the source waits there only, and inside one goes straight on.</summary>
    public double TurnMilliseconds { get; init; } = 250;

    /// <summary>The wait on the finished fight.</summary>
    public double EndMilliseconds { get; init; } = 1000;

    /// <summary>No wait while the player's turn is under way, so that keys are answered at once.</summary>
    public bool HurryInTurn { get; init; }

    /// <summary>Told after each turn or stop of the fight, once what it showed has been taken.</summary>
    public Action? Stepped { get; init; }

    /// <summary>The fight is over and what it showed has been seen.</summary>
    public bool Ended { get; private set; }

    /// <summary>The last turn has been played; what it showed may still be playing.</summary>
    public bool Ending => ending;

    /// <summary>Plays the next turn without the wait between turns, as after the player has answered.</summary>
    public void Hurry() => timer = TurnMilliseconds;

    /// <summary>Waits this long before the next turn.</summary>
    public void Hold(double milliseconds) => hold = milliseconds;

    public void Advance(IndexedCanvas canvas, double milliseconds)
    {
        if (Ended)
        {
            return;
        }

        control?.Advance(canvas, milliseconds);
        // cbtacts.pas:CombatMoveCreature: a step, the view following the creature.
        if (view.Stepping)
        {
            view.AdvanceSteps(canvas, scene, milliseconds);
            cues.ShowMoveLine(canvas, view.MovesShown);
            return;
        }

        if (poseTimer > 0)
        {
            poseTimer -= milliseconds;
            return;
        }

        if (view.Flying)
        {
            if (!view.AdvanceFlight(canvas, scene, milliseconds))
            {
                view.Draw(canvas, scene);
            }

            return;
        }

        if (flights.TryDequeue(out var flight))
        {
            view.BeginFlight(canvas, scene, flight);
            return;
        }

        // charhlp.pas:PrintCreatureMessage and PrintNameStringAnim: a message, and the flash over its creature.
        if (cues.Busy)
        {
            cues.Advance(canvas, scene, milliseconds);
            return;
        }

        if (control is { Announcing: true } or { Noticing: true })
        {
            return;
        }

        if (hold > 0)
        {
            hold -= milliseconds;
            return;
        }

        timer += milliseconds;
        if (ending)
        {
            Ended = timer >= EndMilliseconds;
            return;
        }

        if (!feed.Showing() && !(HurryInTurn && control is { InTurn: true }) && timer < TurnMilliseconds)
        {
            return;
        }

        timer = 0;
        var more = feed.Step();
        ShowWhatHappened(canvas);
        Stepped?.Invoke();
        if (!more)
        {
            ending = true;
            // combat.pas:446-448: after "no" to "continue battle?" there is no wait.
            if (control is { EndedByPlayer: true })
            {
                timer = EndMilliseconds;
            }
        }
    }

    private void ShowWhatHappened(IndexedCanvas canvas)
    {
        // combat.pas:CreatureAction (254): the turn's creature wears the cursor until the view is drawn again.
        if (feed.TakeTurnCursor() is { } shown && control is not { InTurn: true })
        {
            view.DrawCursor(canvas, scene, shown.X, shown.Y, 2);
            ShowPanel(canvas, shown);
        }

        view.QueueSteps(feed.TakeMoves());
        var queued = feed.TakeCues();
        // combatai.pas:461-463: the view moves before the attacker's pose and missile, so a leading move of the view is not queued
        // behind them. After a step it stays queued, to follow the step.
        var first = 0;
        while (!view.Stepping && first < queued.Count && queued[first].Focus is not null)
        {
            view.Focus(canvas, scene, queued[first++]);
        }

        var posed = feed.TakePoses();
        if (posed.Count > 0)
        {
            view.Posed = [.. view.Posed, .. posed];
            view.Draw(canvas, scene);
            poseTimer = PoseMilliseconds;
        }

        foreach (var flight in feed.TakeFlights())
        {
            flights.Enqueue(flight);
        }

        cues.ShowPanel = ShowPanel;
        cues.Queue(queued.Skip(first));
    }

    private void ShowPanel(IndexedCanvas canvas, TCreature creature)
    {
        if (feed.Commands is { } commands)
        {
            control?.PrintInfo(creature, commands, canvas);
        }
    }
}
