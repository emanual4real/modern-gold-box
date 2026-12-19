namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// A row-24 notice shown while slow work runs: ClearBottomLine, then
/// <c>TextRend.displayString(0, 24, LightGreen, Black, text)</c>, then the
/// work (saveload.pas:LoadGame, lines 656-657; SaveGame, lines 791-792).
/// </summary>
/// <remarks>
/// The source shows the notice for as long as the disk work takes. The
/// port's work finishes inside one frame, so the session holds it back:
/// <see cref="Begin"/> shows the notice, the host draws one frame with
/// it, and the host's next update calls <see cref="RunPending"/>, which
/// takes the notice down and does the work.
/// </remarks>
public sealed class PleaseWaitStep
{
    /// <summary>saveload.pas, line 657.</summary>
    public const string LoadingText = "Loading...Please Wait";

    /// <summary>saveload.pas, line 792.</summary>
    public const string SavingText = "Saving...Please Wait";

    /// <summary>LightGreen.</summary>
    public const byte TextColor = 10;

    private Action? work;

    /// <summary>The notice on row 24 while work waits, or null.</summary>
    public string? Text { get; private set; }

    /// <summary>True while work waits for <see cref="RunPending"/>.</summary>
    public bool Pending => work is not null;

    /// <summary>Shows <paramref name="text"/> and holds back <paramref name="pendingWork"/>.</summary>
    public void Begin(string text, Action pendingWork)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(pendingWork);
        if (work is not null)
        {
            throw new InvalidOperationException(
                "Work is already waiting behind a Please Wait notice.");
        }
        Text = text;
        work = pendingWork;
    }

    /// <summary>
    /// Takes the notice down and runs the waiting work. Returns false when
    /// none was waiting.
    /// </summary>
    public bool RunPending()
    {
        if (work is not { } pendingWork)
        {
            return false;
        }
        work = null;
        Text = null;
        pendingWork();
        return true;
    }

    /// <summary>Drops any waiting work and its notice.</summary>
    public void Reset()
    {
        work = null;
        Text = null;
    }
}
