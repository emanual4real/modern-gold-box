using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// The Play / Demo menu that fixmain.pas shows when the introduction ends (100-104) and again after a demo (143-147), on the shared
/// <see cref="HorizontalMenuView"/>. Play (ordinal 0, also Enter on it) goes on to the game; Demo (ordinal 1) starts the demo, which is
/// also what happens when the time runs out (GDVars.autoTimeout with timerCh 'D').
/// </summary>
// DECIDED (user, 2026-12-24): fixmain.pas:100-104 calls the menu with GDVars.autoTimeout and MenuHorizontal's own keys, which are the
// keys of the shared menu (menucore.md MC-1, MC-2, MC-3, MC-8). The port's earlier host keys on this prompt (Up, Down and Space) are
// gone; Left and Right, 4 and 6, the hotkeys P and D and Enter remain. Since 2026-12-27 (user) Escape does nothing, as in DKK
// (TitleChoiceMenu.Ignores).
public static class PlayDemoMenu
{
    /// <summary>fixmain.pas:101: the first menu's label.</summary>
    public const string Query = "Champions of Krynn v1.2";

    /// <summary>fixmain.pas:144: the label after a demo, which the source spells with a capital O.</summary>
    // PORT DEFECT: the port used the first spelling for both until 2026-12-24; the source's second call reads "Champions Of Krynn".
    public const string QueryAfterDemo = "Champions Of Krynn v1.2";

    public const string Words = TitleChoiceMenu.Words;

    public const byte DemoAnswer = TitleChoiceMenu.DemoAnswer;

    /// <summary>fixmain.pas:101: autoTimeout 3000 hundredths of a second.</summary>
    public const double TimeoutMilliseconds = TitleChoiceMenu.TimeoutMilliseconds;

    /// <summary>fixmain.pas:144: autoTimeout 1000 of the menu after the demo.</summary>
    public const double AfterDemoTimeoutMilliseconds = TitleChoiceMenu.AfterDemoTimeoutMilliseconds;

    /// <summary>fixmain.pas:100-102: the menu with its timeout, in the colors of the call (LightMagenta, LightGreen, White).</summary>
    // The port opens the menu after a demo on Demo, as it did before the shared menu (the source keeps GDVars.horizontalChoice from the
    // last call, which this port does not track across screens).
    public static HorizontalMenuView Open(IndexedCanvas canvas, CanvasText text, bool afterDemo = false) =>
        TitleChoiceMenu.Open(
            canvas,
            text,
            afterDemo ? QueryAfterDemo : Query,
            afterDemo ? AfterDemoTimeoutMilliseconds : TimeoutMilliseconds,
            afterDemo ? 2 : 1);

    /// <summary>fixmain.pas:105, 145.</summary>
    public static bool ChoseDemo(byte answer, bool extended) => TitleChoiceMenu.ChoseDemo(answer, extended);
}
