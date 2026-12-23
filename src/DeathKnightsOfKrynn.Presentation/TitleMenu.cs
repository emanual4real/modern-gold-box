using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The menu FixMain shows when the introduction ends (fixmain.pas:60-66): the game's title and the words "Play" and "Demo" on the
/// bottom line. Play (ordinal 0, also Enter) goes on to the game; Demo (ordinal 1) starts demo mode, which is also what happens
/// when thirty seconds pass with no key.
/// </summary>
// Unimplemented: demo mode (fixmain.pas:64, 69-72, 90-101: disk 5 script 2 played by the computer, no keyboard input, text delay 9, the
// introduction and this menu again afterwards with a ten second timeout). Choosing Demo, or the timeout, goes on to the game.
public static class TitleMenu
{
    /// <summary>gdconsts.pas:gameTitle (1131), with its trailing space.</summary>
    public const string GameTitle = "Death Knights Of Krynn 1.10 ";

    /// <summary>gdconsts.pas:playDemoMenu (1183): the words Play and Demo.</summary>
    public const string Words = "Play Demo";

    /// <summary>The answer of the word Demo, and the one the timeout gives (fixmain.pas:61, 64: menuTimeoutKey 1, menuResult = 1).</summary>
    public const byte DemoAnswer = 1;

    /// <summary>fixmain.pas:60: menuTimeout 3000, in hundredths of a second (textrend.pas:GetTicks).</summary>
    public const double TimeoutMilliseconds = 30_000;

    /// <summary>fixmain.pas:62-63: EnableChoices(1) and the menu with its timeout.</summary>
    public static HorizontalMenuView Open(IndexedCanvas canvas, CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        var menu = new HorizontalMenu();
        menu.EnableChoices(1);
        var view = new HorizontalMenuView(text, menu);
        view.SetTimeout(TimeoutMilliseconds, DemoAnswer);
        view.Open(canvas, GameTitle, Words);
        return view;
    }

    /// <summary>fixmain.pas:64: the menu chose Demo (a key such as Escape comes back as its own code).</summary>
    public static bool ChoseDemo(byte answer, bool extended) => answer == DemoAnswer && !extended;
}
