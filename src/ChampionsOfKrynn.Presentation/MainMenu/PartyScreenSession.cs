using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Frames;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>What the host gives a party-menu screen to draw with.</summary>
public sealed record PartyScreenContext(CanvasText Text, IndexedCanvas Canvas, ChampionsFrames Frames, IIconEditorArt IconArt);

/// <summary>
/// The party menu, or a screen it has opened (creation, modification, training, the knight's petition). Like View Character it draws on a canvas, which the
/// host supplies with the font at <see cref="Open"/>, and then takes the keys, clicks and time until it is over.
/// </summary>
public sealed class PartyScreenSession
{
    private readonly Func<PartyScreenContext, FlowScreen> create;
    private readonly bool coversScreen;
    private readonly Action<FlowScreen> ended;
    private readonly Action<FlowScreen>? waiting;
    private FlowScreen? screen;
    private IndexedCanvas? canvas;
    private bool over;
    private bool asked;

    internal PartyScreenSession(Func<PartyScreenContext, FlowScreen> create, Action<FlowScreen> ended, bool coversScreen = false,
        Action<FlowScreen>? waiting = null)
    {
        this.waiting = waiting;
        this.coversScreen = coversScreen;
        this.create = create;
        this.ended = ended;
    }

    /// <summary>True for a screen that draws its own frame and so hides the party menu.</summary>
    public bool CoversScreen => coversScreen || screen is TrainingScreen { ShowsSpellList: true };

    /// <summary>True while the screen reads typed characters; the host then sends them to <see cref="Type"/>.</summary>
    public bool TakesText => screen is not null && !over && screen.TakesText;

    public void Type(char character)
    {
        if (TakesText && character is >= ' ' and <= 'z')
        {
            PressKey(character, false);
        }
    }

    /// <summary>
    /// Draws the screen on <paramref name="target"/>; a second call does nothing. Without <paramref name="frames"/> or
    /// <paramref name="iconArt"/>, frames and icons are left undrawn.
    /// </summary>
    public void Open(CanvasText text, IndexedCanvas target, ChampionsFrames? frames = null, IIconEditorArt? iconArt = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(target);
        if (screen is not null)
        {
            return;
        }
        canvas = target;
        CanvasText.ClearRect(target, 0, 0, 39, 24);
        screen = create(new(text, target, frames ?? new ChampionsFrames(null), iconArt ?? ChampionsIconArt.Create(null, null, null)));
        screen.Open(target);
        Check();
    }

    public void PressKey(char key, bool extended)
    {
        if (screen is null || over)
        {
            return;
        }
        screen.PressKey(canvas!, key, extended);
        Check();
    }

    public void PressClick(int column, int row)
    {
        if (screen is null || over)
        {
            return;
        }
        screen.PressClick(canvas!, column, row);
        Check();
    }

    public void Advance(double elapsedMilliseconds)
    {
        if (screen is null || over)
        {
            return;
        }
        screen.Advance(canvas!, elapsedMilliseconds);
        Check();
    }

    /// <summary>The host has done what a waiting screen asked for.</summary>
    internal void Resume()
    {
        if (screen is null || over)
        {
            return;
        }
        asked = false;
        screen.Continue();
        Check();
    }

    private void Check()
    {
        if (screen!.TakesInput)
        {
            asked = false;
            return;
        }
        if (screen.IsOpen)
        {
            // Ask once: the host goes on advancing this screen in the update that opened the next one.
            if (!asked)
            {
                asked = true;
                waiting?.Invoke(screen);
            }
            return;
        }
        over = true;
        CanvasText.ClearRect(canvas!, 0, 0, 39, 24);
        ended(screen);
    }
}
