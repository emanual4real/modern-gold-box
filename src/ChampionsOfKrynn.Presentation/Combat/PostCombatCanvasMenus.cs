using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// The menus of a <see cref="PostCombatScreenSession"/> on the shared widgets: the "continue" line (postcbt.pas:326 and 612), the loot
/// and Take menus (416 and 487), the coin and item lists (money.pas:498, postcbt.pas:355) and the leave question (503). The session keeps
/// the rules; View Character is the shared character view's.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8), with DKK's party click and DKK's
// extended keys: only Up and Down change the character.
public sealed class PostCombatCanvasMenus(CanvasText text)
{
    /// <summary>The roster's columns and first row beside the loot picture (charhlp.pas:DisplayParty).</summary>
    public const int PanelLeft = 17;

    public const int PanelRight = 38;
    public const int PanelTop = 4;

    private readonly ScreenMenus menus = new(text, InterfaceState.Loot);

    public bool ListShown => menus.ListShown;

    public (int Left, int Top, int Right, int Bottom)? ListWindow => menus.ListWindow;

    public bool Active => menus.Active;

    public void Reset() => menus.Reset();

    /// <summary>Opens or redraws the menu of the session's mode; true when one of these menus takes the input.</summary>
    public bool Sync(PostCombatScreenSession post, IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(post);
        if (post.ShowingMessage)
        {
            menus.Wait();
            return false;
        }
        if (Describe(post) is not { } menu)
        {
            menus.Reset();
            return false;
        }
        menus.Sync(canvas, menu, post.Party.Members.Count, CurrentIndex(post));
        return true;
    }

    public void PressKey(PostCombatScreenSession post, IndexedCanvas canvas, char key, bool extended)
    {
        if (menus.PressKey(canvas, key, extended) is { } answer)
        {
            Apply(post, answer);
        }
    }

    public void PressClick(PostCombatScreenSession post, IndexedCanvas canvas, int column, int row)
    {
        if (menus.PressClick(canvas, column, row) is { } answer)
        {
            Apply(post, answer);
        }
    }

    private static void Apply(PostCombatScreenSession post, ScreenMenuAnswer answer)
    {
        if (post.Mode is PostCombatScreenMode.NpcShare or PostCombatScreenMode.Summary)
        {
            post.Activate();
            return;
        }
        if (answer.Highlight >= 0)
        {
            post.MoveSelection(answer.Highlight - post.CurrentOptionSelection);
        }
        if (answer.PartyIndex >= 0)
        {
            post.SelectMember(answer.PartyIndex);
        }
        else if (answer.ExtendedKey is 72 or 80)
        {
            post.MoveVertical(answer.ExtendedKey == 72 ? -1 : 1);
        }
        else if (answer.ExtendedKey == ScreenMenuAnswer.Escape)
        {
            post.Cancel();
        }
        else if (answer.Word >= 0 && post.Mode == PostCombatScreenMode.TakeItem)
        {
            // postcbt.pas:355: the list's one word is Take.
            post.TakeItemAt(answer.Row);
        }
        else if (answer.Word >= 0 && answer.Word < post.CurrentOptions.Count)
        {
            if (answer.Row >= 0 && answer.Row != post.CoinSelection)
            {
                post.MoveVertical(answer.Row - post.CoinSelection);
            }
            post.ActivateHotkey(post.CurrentOptions[answer.Word][0]);
        }
    }

    private static int CurrentIndex(PostCombatScreenSession post)
    {
        for (var index = 0; index < post.Party.Members.Count; index++)
        {
            if (ReferenceEquals(post.Party.Members[index], post.CurrentCharacter))
            {
                return index;
            }
        }
        return -1;
    }

    private static ScreenMenu? Describe(PostCombatScreenSession post)
    {
        var words = string.Join(' ', post.CurrentOptions);
        ScreenMenu Row() => new(ScreenMenuKind.Row, post.Mode, post.CurrentQuery, words, post.CurrentOptionSelection);
        var panel = (PanelLeft, PanelRight, PanelTop, PanelTop + post.Party.Members.Count - 1);
        return post.Mode switch
        {
            // postcbt.pas:326 and 612.
            PostCombatScreenMode.NpcShare or PostCombatScreenMode.Summary => new(ScreenMenuKind.Prompt, post.Mode, "", words, 0),
            // The leave question is a command row, not a Yes/No menu, so that Up and Down change the character
            // (eclmenu.pas:MenuHorizontalCharacterSelect, 947-951).
            PostCombatScreenMode.Menu or PostCombatScreenMode.TakeKind or PostCombatScreenMode.ConfirmLeave =>
                Row() with { PartyPanel = panel },
            // money.pas:498-499.
            PostCombatScreenMode.TakeCoin => new(ScreenMenuKind.List, post.Mode, post.CurrentQuery, "Select", post.CoinSelection)
            {
                Rows = post.CoinRows,
                Window = (2, 2, 15, 8),
                WithExit = true,
            },
            // postcbt.pas:355-356.
            PostCombatScreenMode.TakeItem => new(ScreenMenuKind.List, post.Mode, post.CurrentQuery, "Take", post.ItemSelection)
            {
                Rows = post.ItemRows,
                Window = (1, 1, 38, 22),
                WithExit = true,
            },
            _ => null,
        };
    }
}
