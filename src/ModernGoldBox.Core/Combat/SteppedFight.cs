namespace ModernGoldBox.Core.Combat;

/// <summary>
/// A fight in progress on a <see cref="CombatLoop{TCreature}"/>, which a screen plays a step at a time with <see cref="Step"/> and shows
/// as it goes.
/// </summary>
public abstract class SteppedFight : IDisposable
{
    private PausableSteps? steps;

    /// <summary>The fight has ended.</summary>
    public bool Finished { get; private set; }

    /// <summary>
    /// Makes <see cref="Step"/> also stop at each thing a screen shows (a step, a pose, a missile, a message), as the source draws it and
    /// goes on; <see cref="Showing"/> is true at such a stop. Set before the first <see cref="Step"/>.
    /// </summary>
    public bool ShowAsItHappens
    {
        set => SetPresenter(value ? Steps.Pause : null);
    }

    /// <summary>True when the last <see cref="Step"/> stopped in the middle of a turn to have something shown.</summary>
    public bool Showing => Steps.Paused;

    private PausableSteps Steps => steps ?? throw new InvalidOperationException("The fight has not been set up.");

    /// <summary>
    /// Plays to the next stop: the end of a creature's turn, a wait for the player, or with <see cref="ShowAsItHappens"/> something to
    /// show. False once the fight is over.
    /// </summary>
    public bool Step()
    {
        if (!Finished && !Steps.MoveNext())
        {
            Finished = true;
            Finish();
        }

        return !Finished;
    }

    /// <summary>Gives up a fight the screen leaves unfinished.</summary>
    public void Dispose()
    {
        steps?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Takes the loop's steps; the derived class calls this once, as it sets the fight up.</summary>
    protected void Play(IEnumerable<bool> loopSteps) => steps = new(loopSteps);

    /// <summary>Gives the fight's parts what to call at each thing to be shown, or null.</summary>
    protected abstract void SetPresenter(Action? present);

    /// <summary>Told once, when the last turn has been played.</summary>
    protected virtual void Finish()
    {
    }
}
