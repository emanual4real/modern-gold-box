namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// One key as GameIo.ReadGameKey delivers it to
/// menucore.pas:MenuHorizontal (lines 247-251): either an ordinary
/// character, or an extended key, which DOS sends as #0 followed by the
/// key's scan code.
/// </summary>
public readonly record struct MenuKey(char Value, bool Extended)
{
    public static MenuKey Enter { get; } = new('\r', false);

    public static MenuKey Escape { get; } = new('\x1b', false);

    public static MenuKey Space { get; } = new(' ', false);

    public static MenuKey Up { get; } = Scan(MenuScanCode.Up);

    public static MenuKey Down { get; } = Scan(MenuScanCode.Down);

    public static MenuKey Left { get; } = Scan(MenuScanCode.Left);

    public static MenuKey Right { get; } = Scan(MenuScanCode.Right);

    public static MenuKey Character(char value) => new(value, false);

    public static MenuKey Scan(byte scanCode) =>
        new((char)scanCode, true);
}

/// <summary>The extended-key scan codes of includes/c_keys.pas (lines 8-19).</summary>
public static class MenuScanCode
{
    public const byte Home = 71;
    public const byte Up = 72;
    public const byte PageUp = 73;
    public const byte Left = 75;
    public const byte Right = 77;
    public const byte End = 79;
    public const byte Down = 80;
    public const byte PageDown = 81;
}
