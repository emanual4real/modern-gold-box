using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>
/// The camp's Save question: "save which game: " and the slot letters A to J (CoK saveload.pas:SaveGame 715-731, DKK 836-860). All ten slots
/// are offered, a letter or Enter on one picks it, and Escape leaves; any other extended key asks again.
/// </summary>
// DECIDED (user, 2026-12-24, compare/camp.md CA-20): DKK's lowercase wording for both games (CoK: "Save Which Game: "). Neither source asks
// before overwriting a used slot.
public static class CampSlotMenu
{
    public const string SaveWhichGame = "save which game: ";
    public const string Words = "A B C D E F G H I J";
    private const byte Escape = 27;

    /// <summary>Opens the question on slot A.</summary>
    public static void OpenSave(HorizontalMenuView menu, IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(menu);
        menu.Menu.EnableChoices(9);
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, SaveWhichGame, Words);
    }

    /// <summary>The slot letter an answer chose; <paramref name="leave"/> is true for Escape; otherwise the menu asks again (null, false).</summary>
    public static char? Answer(byte answer, bool extended, out bool leave)
    {
        leave = extended && answer == Escape;
        return extended || answer > 9 ? null : (char)('A' + answer);
    }
}
