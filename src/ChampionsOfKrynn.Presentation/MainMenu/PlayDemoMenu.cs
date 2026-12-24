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
// gone; Left and Right, 4 and 6, the hotkeys P and D, Enter and Escape remain.
public static class PlayDemoMenu
{
    /// <summary>fixmain.pas:101: the first menu's label.</summary>
    public const string Query = "Champions of Krynn v1.2";

    /// <summary>fixmain.pas:144: the label after a demo, which the source spells with a capital O.</summary>
    // PORT DEFECT: the port used the first spelling for both until 2026-12-24; the source's second call reads "Champions Of Krynn".
    public const string QueryAfterDemo = "Champions Of Krynn v1.2";

    public const string Words = "Play Demo";

    /// <summary>The ordinal of Demo, and the answer the timeout gives (fixmain.pas:101 timerCh 'D').</summary>
    public const byte DemoAnswer = 1;

    /// <summary>fixmain.pas:101: autoTimeout 3000 hundredths of a second.</summary>
    public const double TimeoutMilliseconds = 30_000;

    /// <summary>fixmain.pas:144: autoTimeout 1000 of the menu after the demo.</summary>
    public const double AfterDemoTimeoutMilliseconds = 10_000;

    /// <summary>fixmain.pas:100-102: the menu with its timeout, in the colors of the call (LightMagenta, LightGreen, White).</summary>
    public static HorizontalMenuView Open(IndexedCanvas canvas, CanvasText text, bool afterDemo = false)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        var menu = new HorizontalMenu();
        menu.EnableChoices(DemoAnswer);
        // The port opens the menu after a demo on Demo, as it did before the shared menu (the source keeps GDVars.horizontalChoice from the
        // last call, which this port does not track across screens).
        menu.SelectedChoice = afterDemo ? 2 : 1;
        var view = new HorizontalMenuView(text, menu) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
        view.SetTimeout(afterDemo ? AfterDemoTimeoutMilliseconds : TimeoutMilliseconds, DemoAnswer);
        view.Open(canvas, afterDemo ? QueryAfterDemo : Query, Words);
        return view;
    }

    /// <summary>fixmain.pas:105, 145: the answer is Demo (a key such as Escape comes back as its own code).</summary>
    public static bool ChoseDemo(byte answer, bool extended) => answer == DemoAnswer && !extended;
}
