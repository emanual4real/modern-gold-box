using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// The bottom line of the icon editor on the shared widgets: its command rows (chargen.pas, MenuHorizontal over iconMenuTexts) and
/// "Is this icon ok?" (chargen.pas:1486-1488). The <see cref="CharacterAppearanceSession"/> keeps the rules; the host applies the
/// answer through the screen that owns the editor.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8). The old port drew these rows on
// the text grid, so a click did nothing.
public sealed class AppearanceCanvasMenu(CanvasText text)
{
    /// <summary>The answer for Escape.</summary>
    public const int Cancel = -1;

    private readonly ScreenMenus menus = new(text, InterfaceState.MainMenu);

    /// <summary>Call while the editor is closed, so that the next one draws its menu again.</summary>
    public void Reset() => menus.Reset();

    /// <summary>Opens or redraws the menu of the editor's mode.</summary>
    public void Sync(CharacterAppearanceSession appearance, IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        var confirming = appearance.Mode == CharacterAppearanceMode.Confirmation;
        menus.Sync(canvas, new ScreenMenu(
            confirming ? ScreenMenuKind.YesNo : ScreenMenuKind.Row,
            appearance.Mode,
            confirming ? "Is this icon ok? " : string.Empty,
            string.Join(' ', appearance.Options),
            appearance.Selection)
        {
            // The editor's rows keep the digits as hotkeys ("1st-color", "2nd-color").
            Reinterpret = false,
        });
    }

    /// <summary>The option chosen, <see cref="Cancel"/>, or null while the menu goes on.</summary>
    public int? PressKey(IndexedCanvas canvas, char key, bool extended) => Choice(menus.PressKey(canvas, key, extended));

    public int? PressClick(IndexedCanvas canvas, int column, int row) => Choice(menus.PressClick(canvas, column, row));

    private static int? Choice(ScreenMenuAnswer? answer) => answer switch
    {
        { Word: >= 0 } chosen => chosen.Word,
        { ExtendedKey: ScreenMenuAnswer.Escape } => Cancel,
        // Up, Down and the other extended keys do nothing here (chargen.pas: "if not ext then").
        _ => null,
    };
}
