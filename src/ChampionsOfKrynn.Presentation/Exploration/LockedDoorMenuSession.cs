using ModernGoldBox.Core.Exploration;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>One key's or click's outcome in <see cref="LockedDoorMenuSession"/>.</summary>
/// <param name="Ended">True when MenuHorizontal returned.</param>
/// <param name="Action">
/// The door action the choice runs (explore.pas, lines 495-499 and
/// 516-520); null for Exit, Escape, Space or any other answer.
/// </param>
public readonly record struct LockedDoorMenuResult(
    bool Ended,
    DoorAction? Action = null);

/// <summary>
/// The locked-door menu of explore.pas:ResolveMovement (lines 480-521):
/// <c>MenuHorizontal('Locked. ', menuText, LightMagenta, LightGreen,
/// White, False, False, extendedKey)</c>, with menuText from
/// <see cref="LockedDoorRules.MenuText"/>, on the shared horizontal menu.
/// </summary>
/// <remarks>
/// The highlight is the shared GDVars.horizontalChoice. The host shows
/// the menu only when more than Exit is offered (lines 491-492, 512-513)
/// and carries out the action; the session only reads the keys and clicks.
/// </remarks>
// DECIDED (user, 2026-12-24): the menu takes DKK's keys and clicks (MC-1 to MC-4 in docs/dev/krynn/dkk/compare/menucore.md): Space does
// nothing (CoK menucore.pas:398-400 ends the menu) and a click on blank screen does nothing.
public sealed class LockedDoorMenuSession
{
    /// <summary>The query drawn before the options, in LightMagenta.</summary>
    public const string QueryText = "Locked. ";

    private readonly SharedHorizontalChoice highlight;

    // The menu model draws as it goes; the host draws it where the player sees it (Draw), so this copy needs no font.
    private readonly IndexedCanvas scratch = new(320, 200);
    private readonly CanvasText blank = new(new byte[CanvasText.GlyphCount * CanvasText.CellSize]);
    private HorizontalMenuView? view;
    private string words = string.Empty;
    private string query = QueryText;

    public LockedDoorMenuSession(SharedHorizontalChoice highlight)
    {
        this.highlight = highlight ??
            throw new ArgumentNullException(nameof(highlight));
    }

    /// <summary>True from <see cref="Begin"/> until a key or click ends the menu.</summary>
    public bool IsActive => view is not null;

    /// <summary>
    /// The barrier type the menu was built for: 2 (locked) or 3 (held).
    /// </summary>
    public byte BarrierType { get; private set; }

    /// <summary>The words shown after the query; empty when the menu is not up.</summary>
    public string MenuText => view?.Menu.WorkMenu ?? string.Empty;

    /// <summary>The highlighted word, from 0.</summary>
    public int Selection => view is null ? 0 : view.Menu.SelectedChoice - 1;

    /// <summary>
    /// Builds the menu for <paramref name="options"/>. Returns false, and
    /// shows nothing, when only Exit is left: the source then calls
    /// ChangeBarrierImpassable (lines 491-492, 512-513), which returns at
    /// once (lines 53-66).
    /// </summary>
    public bool Begin(DoorOptions options, byte barrierType)
    {
        var text = LockedDoorRules.MenuText(options);
        if (text == LockedDoorRules.ExitOnlyMenuText)
        {
            view = null;
            return false;
        }
        BarrierType = barrierType;
        words = text;
        // With no Bash the source's text starts with a space, which it draws; the shared menu starts at the first word.
        query = text.StartsWith(' ') ? QueryText + " " : QueryText;
        var menu = new HorizontalMenu { SelectedChoice = highlight.Value + 1 };
        menu.EnableChoices(19);
        view = new HorizontalMenuView(blank, menu);
        view.Open(scratch, query, words);
        // menucore.pas, lines 209-210: a highlight past the menu's words falls back to the first.
        highlight.Value = Selection;
        return true;
    }

    /// <summary>Draws the menu's row on a canvas the host shows.</summary>
    public void Draw(IndexedCanvas canvas, CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        if (view is not null)
        {
            new HorizontalMenuView(text, view.Menu).Open(canvas, query, words);
        }
    }

    /// <summary>
    /// Applies one key with <c>reinterpret = False</c>: Left/Right and
    /// '4'/'6' move the highlight, a hotkey on the menu or Enter chooses,
    /// Escape ends with no action, other characters are ignored, and every
    /// other extended key ends the menu with no action (menucore.pas, lines
    /// 247-421).
    /// </summary>
    public LockedDoorMenuResult HandleKey(MenuKey key)
    {
        var current = Require();
        var answer = current.PressKey(scratch, key.Value, key.Extended);
        highlight.Value = current.Menu.SelectedChoice - 1;
        return answer is { } chosen ? Result(current.Menu, chosen, current.Menu.ExtendedKey) : new(false);
    }

    /// <summary>
    /// A click on a character cell (menucore.pas, lines 278-361): a word is chosen; on the 3D view's cells it is an arrow key, which
    /// ends the menu with no action.
    /// </summary>
    public LockedDoorMenuResult HandleClick(int column, int row)
    {
        var current = Require();
        // The menu comes from a step in the arrow keys' mode (extendedMode 1), in the 3D view.
        var answer = current.PressClick(
            scratch,
            column,
            row,
            new MenuClickContext { Interface = InterfaceState.View3D, ExtendedMode = true });
        highlight.Value = current.Menu.SelectedChoice - 1;
        return answer is null ? new(false) : Result(current.Menu, answer.Value, answer.Extended);
    }

    private HorizontalMenuView Require() => view ??
        throw new InvalidOperationException(
            "The locked-door menu is not up; call Begin first.");

    private LockedDoorMenuResult Result(HorizontalMenu menu, byte answer, bool extended)
    {
        view = null;
        // SOURCE DEFECT: explore.pas, lines 495-499 and 516-520 test the
        // choice without extendedKey, and MenuHorizontal returns an
        // extended key's scan code as the choice (menucore.pas, line 265),
        // so Down (80, 'P') and F8 (66, 'B') run Pick and Bash.
        // PORT DEFECT: (user override, explore.pas, lines 495-499 and
        // 516-520) an extended key runs no door action; it ends the menu
        // as Exit does.
        // Every word is enabled, so the answer is the word's place in the menu.
        var action = extended || answer >= menu.WordCount ? null : menu.Keys[answer] switch
        {
            'B' => DoorAction.Bash,
            'P' => DoorAction.Pick,
            'K' => DoorAction.Knock,
            _ => (DoorAction?)null,
        };
        return new(true, action);
    }
}
