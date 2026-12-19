namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// The answer that ends a menucore.pas:MenuHorizontal call: the returned
/// character and the <c>ext</c> flag (lines 428-429).
/// </summary>
public readonly record struct MenuHorizontalAnswer(char Choice, bool Extended);

/// <summary>
/// The keyboard dispatch of menucore.pas:MenuHorizontal (lines 247-421)
/// applied one key at a time to a <see cref="HorizontalMenuSession"/>, whose
/// <see cref="HorizontalMenuSession.Selection"/> stands for
/// GDVars.horizontalChoice.
/// </summary>
/// <remarks>
/// Unimplemented: the mouse branch of Enter (menucore.pas, lines 279-361:
/// party-row picks, map clicks and row-24 option hotspots) and the
/// joystick drain (lines 426-429). Enter always takes the no-mouse path
/// (lines 359-363).
/// Unimplemented: the auto-answer timer (lines 238-244). Only
/// fixmain.pas (lines 101, 144) sets GDVars.autoTimeout, and resets it
/// afterwards, so no menu that uses this router runs with it.
/// Unimplemented: the <c>animate</c> frame advance (lines 221-237).
/// </remarks>
public static class MenuHorizontalInput
{
    private const char EscapeKey = '\x1b';
    private const char EnterKey = '\r';

    /// <summary>
    /// gdconsts.pas:digitScanCodes (lines 565-567): the scan code each
    /// digit 1-9 stands for. '5' is a space (32).
    /// </summary>
    private static readonly byte[] DigitScanCodes =
    [
        MenuScanCode.End,
        MenuScanCode.Down,
        MenuScanCode.PageDown,
        MenuScanCode.Left,
        32,
        MenuScanCode.Right,
        MenuScanCode.Home,
        MenuScanCode.Up,
        MenuScanCode.PageUp,
    ];

    /// <summary>
    /// Applies one key. Returns null while the menu stays up (a highlight
    /// move or an ignored key), else the answer that ends it.
    /// </summary>
    public static MenuHorizontalAnswer? Route(
        HorizontalMenuSession menu,
        MenuKey key,
        bool reinterpret)
    {
        ArgumentNullException.ThrowIfNull(menu);
        var optionCount = menu.Options.Count;
        if (key.Extended)
        {
            // Lines 253-266: with several options Left and Right move the
            // highlight with wrap; every other extended key ends the menu.
            if (optionCount > 1)
            {
                if (key.Value == (char)MenuScanCode.Left)
                {
                    menu.Move(-1);
                    return null;
                }
                if (key.Value == (char)MenuScanCode.Right)
                {
                    menu.Move(1);
                    return null;
                }
            }
            return new(key.Value, true);
        }

        switch (key.Value)
        {
            case EscapeKey:
                // Lines 272-276.
                return new('\0', false);
            case EnterKey:
                // Lines 362-366: the highlighted option's first character.
                return new(menu.SelectedHotkey, false);
            case '4':
                // Lines 368-382.
                if (optionCount > 1)
                {
                    menu.Move(-1);
                    return null;
                }
                return reinterpret
                    ? new(Reinterpret('4'), true)
                    : new('4', false);
            case '6':
                // Lines 383-397.
                if (optionCount > 1)
                {
                    menu.Move(1);
                    return null;
                }
                return reinterpret
                    ? new(Reinterpret('6'), true)
                    : new('6', false);
        }

        // Lines 398-420.
        var ch = char.ToUpperInvariant(key.Value);
        var done = false;
        if (ch == ' ')
        {
            done = true;
        }
        else if (ch is >= '0' and <= '9' or >= 'A' and <= 'Z')
        {
            // Lines 401-409 scan the whole menu, so the last option with
            // this hotkey is highlighted.
            for (var index = 0; index < optionCount; index++)
            {
                if (menu.Options[index].Hotkey == ch)
                {
                    menu.Select(index);
                    done = true;
                }
            }
        }
        if (reinterpret && ch is >= '1' and <= '9' or '\\')
        {
            // Lines 415-422.
            // SOURCE DEFECT: menucore.pas, line 418 turns '\' into the
            // character '7' (55) and returns it as an extended key, where
            // the digit '7' is reinterpreted as Home (71). No caller
            // tests scan code 55, so '\' acts as an unknown extended key.
            return new(
                ch == '\\' ? '7' : Reinterpret(ch),
                true);
        }
        return done ? new(ch, false) : null;
    }

    private static char Reinterpret(char digit) =>
        (char)DigitScanCodes[digit - '1'];
}
