using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// The menus of a <see cref="PostCombatScreenSession"/> on the shared widgets: the "continue" line (postcbt.pas:326 and 612) and the
/// shared <see cref="TreasureScreen"/> for the loot and Take menus. The session keeps the rules; View Character is the shared character
/// view's.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8), with DKK's party click and DKK's
// extended keys: only Up and Down change the character.
public sealed class PostCombatCanvasMenus(CanvasText text)
{
    private readonly ScreenMenus prompt = new(text, InterfaceState.Loot);
    private TreasureScreen? treasure;
    private PostCombatScreenSession? owner;

    /// <summary>True while the treasure screen is up.</summary>
    private bool OnTreasure => owner is { Mode: PostCombatScreenMode.Treasure } && treasure is { IsOpen: true };

    /// <summary>The list's window in character cells, when one is on screen.</summary>
    public (int Left, int Top, int Right, int Bottom)? ListWindow =>
        OnTreasure && treasure!.ListShown ? treasure.ListWindow : null;

    /// <summary>True while a list or the amount line is up, over the window frame rather than the loot interface.</summary>
    public bool OverWindow => OnTreasure && treasure!.OverWindow;

    /// <summary>True while the leave question is up, in rows 17 to 22.</summary>
    public bool AskingToLeave => OnTreasure && treasure!.AskingToLeave;

    /// <summary>True while these menus have drawn the bottom line.</summary>
    public bool Active => OnTreasure ? owner!.CastMessage is null : prompt.Active;

    public void Reset()
    {
        prompt.Reset();
        treasure = null;
        owner = null;
    }

    /// <summary>Opens or goes on with the menu of the session's mode; true when one of these menus takes the input.</summary>
    public bool Sync(PostCombatScreenSession post, IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(post);
        if (!ReferenceEquals(owner, post))
        {
            Reset();
            owner = post;
        }
        if (post.ShowingMessage)
        {
            prompt.Wait();
            return false;
        }
        switch (post.Mode)
        {
            case PostCombatScreenMode.NpcShare or PostCombatScreenMode.Summary:
                // postcbt.pas:326 and 612.
                prompt.Sync(canvas, new(ScreenMenuKind.Prompt, post.Mode, "", PostCombatScreenSession.ContinuePrompt, 0));
                return true;
            case PostCombatScreenMode.Treasure:
                prompt.Reset();
                if (treasure is null)
                {
                    CanvasText.ClearRect(canvas, 0, 0, 39, 24);
                    treasure = new TreasureScreen(text, InterfaceState.Loot, post);
                    treasure.Open(canvas);
                }
                else if (treasure.Request != TreasureRequest.None)
                {
                    // The sheet and Detect Magic are over, or the interface has been drawn again.
                    treasure.Continue(canvas);
                }
                Answer(post, canvas);
                return post.Mode == PostCombatScreenMode.Treasure;
            default:
                prompt.Reset();
                return false;
        }
    }

    public void PressKey(PostCombatScreenSession post, IndexedCanvas canvas, char key, bool extended)
    {
        if (post.Mode == PostCombatScreenMode.Treasure && treasure is { } screen)
        {
            screen.PressKey(canvas, key, extended);
            Answer(post, canvas);
        }
        else if (prompt.PressKey(canvas, key, extended) is not null)
        {
            post.Activate();
        }
    }

    public void PressClick(PostCombatScreenSession post, IndexedCanvas canvas, int column, int row)
    {
        if (post.Mode == PostCombatScreenMode.Treasure && treasure is { } screen)
        {
            screen.PressClick(canvas, column, row);
            Answer(post, canvas);
        }
        else if (prompt.PressClick(canvas, column, row) is not null)
        {
            post.Activate();
        }
    }

    /// <summary>Time passes: a bottom-line message of the treasure screen runs out.</summary>
    public void Advance(PostCombatScreenSession post, IndexedCanvas canvas, double elapsedSeconds)
    {
        if (post.Mode == PostCombatScreenMode.Treasure && treasure is { ShowingMessage: true } screen)
        {
            screen.Advance(canvas, elapsedSeconds * 1000);
            Answer(post, canvas);
        }
    }

    // What the shared screen asks for after a key, a click or time.
    private void Answer(PostCombatScreenSession post, IndexedCanvas canvas)
    {
        switch (treasure!.Request)
        {
            case TreasureRequest.View:
                post.ViewMember();
                break;
            case TreasureRequest.Detect:
                post.DetectMagic();
                break;
            case TreasureRequest.Redraw:
                treasure.Continue(canvas);
                break;
            case TreasureRequest.Closed:
                post.CloseTreasure();
                break;
        }
    }
}
