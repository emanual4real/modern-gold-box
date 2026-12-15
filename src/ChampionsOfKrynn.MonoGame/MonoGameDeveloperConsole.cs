using ChampionsOfKrynn.Presentation.Developer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

// Developer tool: not present in the Pascal source; gated like cmpStr
// (modeinit.pas:10). Draws DeveloperConsoleSession over the top of the
// screen and turns keys into console actions. Characters arrive through
// OnTextInput; editing and navigation keys through Update.
internal sealed class MonoGameDeveloperConsole
{
    public const Keys ToggleKey = Keys.OemTilde;
    public const int Columns = MonoGameTextScreen.Width / MonoGameTextScreen.CharacterWidth;
    public const int ScrollbackRows = 14;

    private const byte TitleForeground = 0;
    private const byte TitleBackground = 7;
    private const byte TextForeground = 15;
    private const byte InputForeground = 14;
    private const byte Background = 1;

    private readonly DeveloperConsoleSession session;
    private readonly InputEdgeTracker<Keys> input = new();

    public MonoGameDeveloperConsole(DeveloperConsoleSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
    }

    public bool IsOpen => session.IsOpen;

    public void Open(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
        session.Open();
    }

    public void Close()
    {
        session.Close();
    }

    public void OnTextInput(object? sender, TextInputEventArgs args)
    {
        session.Type(args.Character);
    }

    public void Update(KeyboardState keyboard)
    {
        input.Update(keyboard.GetPressedKeys());
        if (!session.IsOpen)
        {
            return;
        }
        if (input.IsPressed(Keys.Enter))
        {
            session.Submit();
        }
        if (input.IsPressed(Keys.Back))
        {
            session.Backspace();
        }
        if (input.IsPressed(Keys.Escape))
        {
            if (session.Input.Length > 0)
            {
                session.ClearInput();
            }
            else
            {
                session.Close();
            }
        }
        if (input.IsPressed(Keys.Up))
        {
            session.HistoryPrevious();
        }
        if (input.IsPressed(Keys.Down))
        {
            session.HistoryNext();
        }
        if (input.IsPressed(Keys.PageUp))
        {
            session.ScrollUp(ScrollbackRows - 1);
        }
        if (input.IsPressed(Keys.PageDown))
        {
            session.ScrollDown(ScrollbackRows - 1);
        }
    }

    public void Draw(SpriteBatch spriteBatch, MonoGameTextScreen screen)
    {
        if (!session.IsOpen)
        {
            return;
        }
        var title = session.ScrollOffset > 0
            ? $" DEVELOPER CONSOLE  (scrolled {session.ScrollOffset})"
            : " DEVELOPER CONSOLE  ` or Esc closes";
        screen.DrawText(spriteBatch, 0, 0, TitleForeground, TitleBackground, Fit(title));

        var lines = session.VisibleLines(ScrollbackRows, Columns);
        var blank = ScrollbackRows - lines.Count;
        for (var row = 0; row < ScrollbackRows; row++)
        {
            var text = row < blank ? string.Empty : lines[row - blank];
            screen.DrawText(spriteBatch, 0, row + 1, TextForeground, Background, Fit(text));
        }

        var inputLine = session.InputLine(Columns);
        screen.DrawText(
            spriteBatch,
            0,
            ScrollbackRows + 1,
            InputForeground,
            Background,
            Fit(inputLine));
        // A block cursor: the original font has no underscore glyph.
        screen.DrawText(
            spriteBatch,
            inputLine.Length,
            ScrollbackRows + 1,
            Background,
            InputForeground,
            " ");
    }

    private static string Fit(string text)
    {
        var fitted = text.Length >= Columns ? text[..Columns] : text.PadRight(Columns);
        return string.Create(fitted.Length, fitted, static (span, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                span[index] = Displayable(source[index]);
            }
        });
    }

    // The original font holds 64 glyphs and is indexed by character mod 64
    // (GameFontCodec.Glyph), so @ [ \ ] ^ _ { | } show as unrelated glyphs.
    // Substitute characters the font has.
    private static char Displayable(char character) =>
        character switch
        {
            '[' or '{' => '(',
            ']' or '}' => ')',
            '|' or '\\' => '/',
            '_' => '-',
            '^' => '\'',
            '@' => 'A',
            _ => character,
        };
}
