using Microsoft.Xna.Framework.Input;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// The key a shared menu reads from the keyboard: menucore.pas:MenuHorizontal's key loop (arrow keys are extended codes).
/// Champions of Krynn and Pool of Radiance read their keys here.
/// </summary>
// Death Knights of Krynn does not match and reads its own (DeathKnightsOfKrynn.MonoGame.DkkInput): the number pad with Num
// Lock off is the arrows, Home, End, Page Up and Page Down there; it takes letters, digits and Space as typed characters;
// and it has Backspace and the Ctrl and Alt commands.
// Unimplemented: CoK's gameio.pas:ReadGameKey also turns the sound off and on with Ctrl-S; no Ctrl command is read here.
public static class MenuKeys
{
    // In order of precedence, when more than one key went down at once.
    private static readonly (Keys Key, char Character, bool Extended)[] Table = Build();

    /// <summary>
    /// Whether a held key repeats (<see cref="ModernGoldBox.Presentation.InputEdgeTracker{T}"/>): every key but the
    /// function keys, which switch the display, and the modifiers.
    /// </summary>
    public static bool Repeats(Keys key) => key is not (>= Keys.F1 and <= Keys.F24 or Keys.LeftShift or Keys.RightShift
        or Keys.LeftControl or Keys.RightControl or Keys.LeftAlt or Keys.RightAlt);

    /// <summary>The first of the keys that went down, or null for none.</summary>
    public static (char Character, bool Extended)? Of(Func<Keys, bool> pressed)
    {
        ArgumentNullException.ThrowIfNull(pressed);
        foreach (var (key, character, extended) in Table)
        {
            if (pressed(key))
            {
                return (character, extended);
            }
        }
        return null;
    }

    /// <summary>What one key is, or null when the menus do not read it.</summary>
    public static (char Character, bool Extended)? Of(Keys key) => Of(candidate => candidate == key);

    /// <summary>
    /// A fight's command among the keys that went down while Alt is held, as its extended scan code: Alt-Q, Alt-A, Alt-X or
    /// Alt-M (CoK combat.pas:346-358, PoR OVL08.PAS:228-270); null for none.
    /// </summary>
    public static (char Character, bool Extended)? OfAlt(Func<Keys, bool> pressed)
    {
        ArgumentNullException.ThrowIfNull(pressed);
        return pressed(Keys.Q) ? ((char)16, true)
            : pressed(Keys.A) ? ((char)30, true)
            : pressed(Keys.X) ? ((char)45, true)
            : pressed(Keys.M) ? ((char)50, true)
            : null;
    }

    /// <summary>
    /// The key a typed line reads from the keys that went down: Backspace, Delete, Enter, Escape or an arrow or page key. The
    /// characters come from the window's text input, its control characters left out.
    /// </summary>
    public static (char Character, bool Extended)? OfTypedLine(Func<Keys, bool> pressed)
    {
        ArgumentNullException.ThrowIfNull(pressed);
        if (pressed(Keys.Back))
        {
            return ('\b', false);
        }
        if (pressed(Keys.Delete))
        {
            return ((char)83, true);
        }
        return Of(pressed) is var (character, extended) && (extended || character is '\r' or (char)27)
            ? (character, extended)
            : null;
    }

    private static (Keys, char, bool)[] Build()
    {
        var table = new List<(Keys, char, bool)>
        {
            (Keys.Left, (char)75, true), (Keys.Right, (char)77, true), (Keys.Up, (char)72, true), (Keys.Down, (char)80, true),
            (Keys.PageUp, (char)73, true), (Keys.PageDown, (char)81, true), (Keys.Home, (char)71, true), (Keys.End, (char)79, true),
            (Keys.Escape, (char)27, false), (Keys.Enter, (char)13, false), (Keys.Space, ' ', false),
        };
        for (var letter = Keys.A; letter <= Keys.Z; letter++)
        {
            table.Add((letter, (char)('A' + (letter - Keys.A)), false));
        }
        for (var digit = 0; digit <= 9; digit++)
        {
            table.Add((Keys.D0 + digit, (char)('0' + digit), false));
            table.Add((Keys.NumPad0 + digit, (char)('0' + digit), false));
        }
        return [.. table];
    }
}
