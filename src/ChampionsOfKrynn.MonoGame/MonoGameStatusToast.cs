using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// Shows a session's status text on the bottom line for a short time
/// whenever the text changes.
/// </summary>
internal sealed class MonoGameStatusToast
{
    public const double DisplaySeconds = 1.2;

    private readonly PresentationPause pause = new();
    private string observed = string.Empty;
    private int observedSerial;
    private string text = string.Empty;

    public void Update(string status, double elapsedSeconds, double displaySeconds = DisplaySeconds, int serial = 0)
    {
        status ??= string.Empty;
        if (!string.Equals(status, observed, StringComparison.Ordinal) || serial != observedSerial)
        {
            observed = status;
            observedSerial = serial;
            text = status;
            if (status.Length == 0)
            {
                pause.Cancel();
            }
            else
            {
                pause.Start(displaySeconds);
            }
        }
        if (pause.Advance(elapsedSeconds))
        {
            text = string.Empty;
        }
    }

    /// <summary>True while the text is on the bottom line.</summary>
    public bool IsShowing => pause.IsWaiting && text.Length > 0;

    public void Reset()
    {
        pause.Cancel();
        observed = string.Empty;
        observedSerial = 0;
        text = string.Empty;
    }

    public void Draw(MonoGameTextScreen screen, byte color)
    {
        if (!pause.IsWaiting || text.Length == 0)
        {
            return;
        }
        screen.ClearArea(0, 24, 40, 1);
        screen.Write(
            0,
            24,
            color,
            0,
            text.Length <= 40 ? text : text[..40]);
    }
}
