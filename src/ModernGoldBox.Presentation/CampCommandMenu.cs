using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The words of the camp menu, in the order of their ordinals (gdconsts.pas:campMenu, DKK 1274).</summary>
public enum CampCommandChoice
{
    Save,
    View,
    Magic,
    Rest,
    Alter,
    Fix,
    Exit,
}

/// <summary>
/// camp.pas:CampMainMenu's menu (DKK 1295-1357, CoK 1132-1199): "Save View Magic Rest Alter Fix Exit" on the bottom line. An arrow key or
/// Page key selects another party member, and Escape is Exit. What each word does is the game's.
/// </summary>
// DECIDED (user, 2026-12-24): DKK's menu for both games (compare/camp.md CA-10, CA-11). CoK's source (camp.pas:1132-1199) reads letter
// keys through MenuHorizontal and opens with the first word again after each choice, as DKK does.
public sealed class CampCommandMenu(HorizontalMenuView menu, PartyRosterPanel panel, ICampPartyState state)
{
    public const string Words = "Save View Magic Rest Alter Fix Exit";
    private const byte Escape = 27;

    /// <summary>The menu with the first word selected.</summary>
    public void Open(IndexedCanvas canvas)
    {
        menu.Menu.EnableChoices(6);
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, "", Words);
    }

    /// <summary>Acts on the menu's answer; returns the word chosen, or null when the answer only moved to another party member.</summary>
    public CampCommandChoice? Answer(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            // camp.pas:1324-1330: Escape is Exit; any other extended key moves the current member.
            if (answer == Escape)
            {
                return CampCommandChoice.Exit;
            }
            panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, false, state.Interface, false);
            state.SelectAdjacent(answer);
            panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, true, state.Interface, false);
            Open(canvas);
            return null;
        }
        return (CampCommandChoice)Math.Min(answer, (byte)6);
    }
}
