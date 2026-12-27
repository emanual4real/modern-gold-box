using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>
/// The "Play Demo" menu that fixmain.pas shows when the introduction ends and after a demo. Play (ordinal 0) goes on to the game; Demo
/// (ordinal 1) starts the demo, which is also what happens when the time runs out.
/// </summary>
public static class TitleChoiceMenu
{
    public const string Words = "Play Demo";

    /// <summary>The ordinal of Demo, and the answer the timeout gives.</summary>
    public const byte DemoAnswer = 1;

    /// <summary>fixmain.pas: 3000 hundredths of a second.</summary>
    public const double TimeoutMilliseconds = 30_000;

    /// <summary>fixmain.pas: 1000 hundredths of the menu after the demo.</summary>
    public const double AfterDemoTimeoutMilliseconds = 10_000;

    /// <summary>The menu after <paramref name="label"/>, with its timeout; <paramref name="selected"/> counts the words from 1.</summary>
    public static HorizontalMenuView Open(
        IndexedCanvas canvas, CanvasText text, string label, double timeoutMilliseconds = TimeoutMilliseconds, int selected = 1)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        var menu = new HorizontalMenu();
        menu.EnableChoices(DemoAnswer);
        menu.SelectedChoice = selected;
        var view = new HorizontalMenuView(text, menu) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
        view.SetTimeout(timeoutMilliseconds, DemoAnswer);
        view.Open(canvas, label, Words);
        return view;
    }

    /// <summary>
    /// True for a key the host does not pass to the menu: Escape, and every extended key but Left and Right. Only Enter, a word's letter,
    /// a click or the timeout answers.
    /// </summary>
    // DECIDED (user, 2026-12-23 DKK, 2026-12-27 CoK): menucore.pas ends the menu on Escape and on any extended key, and fixmain.pas
    // (CoK 100-106, DKK 64-66) then plays; here these keys do nothing.
    public static bool Ignores(char key, bool extended) =>
        extended ? key is not ((char)75 or (char)77) : key == (char)27;

    /// <summary>The answer is Demo (a key such as Escape comes back as its own code).</summary>
    public static bool ChoseDemo(byte answer, bool extended) => answer == DemoAnswer && !extended;
}
