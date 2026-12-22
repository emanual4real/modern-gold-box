using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>What the camp menu's player chose.</summary>
public enum CampChoice
{
    Save,
    View,
    Magic,
    Rest,
    Alter,
    Fix,
    Exit,

    /// <summary>An arrow key or Page key, which selects an adjacent party member (the code is in <see cref="CampAnswer.Key"/>).</summary>
    SelectAdjacent,

    /// <summary>The answer to "Quit to DOS" after a save: yes.</summary>
    QuitYes,

    /// <summary>The answer to "Quit to DOS" after a save: no.</summary>
    QuitNo,
}

public sealed record CampAnswer(CampChoice Choice, byte Key);

/// <summary>
/// camp.pas:CampMainMenu's menu (1295-1359): "the party makes camp" over the horizontal menu Save View Magic Rest Alter Fix Exit, with
/// the Quit to DOS question after a save. The host acts on each answer, so the update loop never blocks.
/// </summary>
// Unimplemented: the sub-menus the choices open (View, Magic, Rest, Alter, Fix: camp.pas, viewchar.pas), which the host leaves out.
public sealed class CampMenu(CanvasText text, HorizontalMenuView menu)
{
    public const string PartyMakesCamp = "the party makes camp";
    public const string Words = "Save View Magic Rest Alter Fix Exit";
    public const string QuitToDos = "Quit to DOS ";
    private const byte LightGreen = 10;
    private const byte Escape = 27;

    private bool quitQuestion;

    /// <summary>True from <see cref="Begin"/> until Exit.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>camp.pas:1306-1321: the message window is cleared, the heading is written, and the menu opens with the first word selected.</summary>
    public void Begin(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        text.DisplayString(canvas, 1, 18, LightGreen, 0, PartyMakesCamp);
        IsOpen = true;
        Reopen(canvas);
    }

    /// <summary>The menu again after a choice that returns to it (camp.pas:1322-1326).</summary>
    public void Reopen(IndexedCanvas canvas)
    {
        quitQuestion = false;
        menu.Menu.EnableChoices(6);
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, "", Words);
    }

    /// <summary>camp.pas:1342: after the save, YesNoMenu(quitToDosPrompt, noKey).</summary>
    public void AskQuit(IndexedCanvas canvas)
    {
        quitQuestion = true;
        menu.OpenYesNo(canvas, QuitToDos, 1);
    }

    public CampAnswer? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (menu.PressKey(canvas, key, extended) is not { } answer)
        {
            return null;
        }
        return Interpret(answer);
    }

    public CampAnswer? PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        if (menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return null;
        }
        return Interpret(click.Value);
    }

    private CampAnswer Interpret(byte answer)
    {
        if (quitQuestion)
        {
            quitQuestion = false;
            return new CampAnswer(answer == 0 ? CampChoice.QuitYes : CampChoice.QuitNo, answer);
        }
        if (menu.Menu.ExtendedKey)
        {
            // camp.pas:1324-1330: Escape is Exit; any other extended key moves the current member.
            return answer == Escape ? new CampAnswer(CampChoice.Exit, answer) : new CampAnswer(CampChoice.SelectAdjacent, answer);
        }
        return new CampAnswer((CampChoice)Math.Min(answer, (byte)6), answer);
    }

    /// <summary>camp.pas:1354-1357: the window and the bottom line are cleared when the camp ends.</summary>
    public void End(IndexedCanvas canvas)
    {
        IsOpen = false;
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
    }
}
