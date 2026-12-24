using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The words of the camp's Magic menu, in the order of their ordinals (gdconsts.pas:magicMenu, DKK 1276).</summary>
public enum CampMagicChoice
{
    Cast,
    Memorize,
    Scribe,
    Display,
    Rest,
    Exit,
}

/// <summary>
/// camp.pas:CampMagicMenu (DKK 671-697, CoK 709-731): "Cast Memorize Scribe Display Rest Exit". The highlighted word is kept while the
/// menu is open, through another member, a spell menu or a rest. An arrow or Page key selects another member; Escape is Exit.
/// </summary>
// DECIDED (user, 2026-12-24): DKK's menu for both games (compare/camp.md CA-10, CA-11).
public sealed class CampMagicMenu(HorizontalMenuView menu, PartyRosterPanel panel, ICampPartyState state)
{
    public const string Words = "Cast Memorize Scribe Display Rest Exit";
    private const byte Escape = 27;
    private int choice = 1;

    /// <summary>Enters the Magic menu from the camp menu: the first word is selected.</summary>
    public void Begin(IndexedCanvas canvas)
    {
        choice = 1;
        Open(canvas);
    }

    /// <summary>The menu again, on the word last chosen.</summary>
    public void Open(IndexedCanvas canvas)
    {
        menu.Menu.EnableChoices(5);
        menu.Menu.SelectedChoice = choice;
        menu.Open(canvas, "", Words);
    }

    /// <summary>Acts on the menu's answer; returns the word chosen, or null when the answer only moved to another member.</summary>
    public CampMagicChoice? Answer(IndexedCanvas canvas, byte answer, bool extended)
    {
        choice = menu.Menu.SelectedChoice;
        if (extended)
        {
            if (answer == Escape)
            {
                return CampMagicChoice.Exit;
            }
            panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, false, state.Interface, false);
            state.SelectAdjacent(answer);
            panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, true, state.Interface, false);
            Open(canvas);
            return null;
        }
        return (CampMagicChoice)Math.Min(answer, (byte)5);
    }
}
