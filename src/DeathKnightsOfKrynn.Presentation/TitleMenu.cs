using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The menu FixMain shows when the introduction ends (fixmain.pas:60-66): the game's title and the words "Play" and "Demo" on the
/// bottom line. Play (ordinal 0, also Enter) goes on to the game; Demo (ordinal 1) starts demo mode, which is also what happens
/// when thirty seconds pass with no key.
/// </summary>
public static class TitleMenu
{
    /// <summary>gdconsts.pas:gameTitle (1131), with its trailing space.</summary>
    public const string GameTitle = "Death Knights Of Krynn 1.10 ";

    /// <summary>gdconsts.pas:playDemoMenu (1183): the words Play and Demo.</summary>
    public const string Words = TitleChoiceMenu.Words;

    /// <summary>The answer of the word Demo, and the one the timeout gives (fixmain.pas:61, 64: menuTimeoutKey 1, menuResult = 1).</summary>
    public const byte DemoAnswer = TitleChoiceMenu.DemoAnswer;

    /// <summary>fixmain.pas:60: menuTimeout 3000, in hundredths of a second (textrend.pas:GetTicks).</summary>
    public const double TimeoutMilliseconds = TitleChoiceMenu.TimeoutMilliseconds;

    /// <summary>fixmain.pas:94: menuTimeout 1000 of the menu after the demo.</summary>
    public const double AfterDemoTimeoutMilliseconds = TitleChoiceMenu.AfterDemoTimeoutMilliseconds;

    /// <summary>fixmain.pas:62-63: EnableChoices(1) and the menu with its timeout.</summary>
    public static HorizontalMenuView Open(IndexedCanvas canvas, CanvasText text, double timeoutMilliseconds = TimeoutMilliseconds) =>
        TitleChoiceMenu.Open(canvas, text, GameTitle, timeoutMilliseconds);

    /// <summary>fixmain.pas:64: the menu chose Demo (a key such as Escape comes back as its own code).</summary>
    public static bool ChoseDemo(byte answer, bool extended) => TitleChoiceMenu.ChoseDemo(answer, extended);
}
