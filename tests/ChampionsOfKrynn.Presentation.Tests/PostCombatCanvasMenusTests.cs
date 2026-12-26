using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// The post-combat and loot menus on the shared widgets (postcbt.pas:326, 355, 416, 487 and 503).
public sealed class PostCombatCanvasMenusTests
{
    private const char Enter = '\r';
    private const char Escape = (char)27;
    private const char Down = (char)80;

    [Fact]
    public void TheSummaryShowsItsContinueLineHighlighted()
    {
        // postcbt.pas:326; menucore.pas:DisplayOption draws a menu with no capital letter highlighted as a whole.
        var (_, _, canvas) = Open(items: 1);
        var length = PostCombatScreenSession.ContinuePrompt.Length;
        var bottom = Enumerable.Range(24 * CanvasText.CellSize, CanvasText.CellSize)
            .SelectMany(y => Enumerable.Range(0, length * CanvasText.CellSize).Select(x => canvas[x, y]));

        Assert.All(bottom, color => Assert.Equal((byte)15, color));
    }

    [Fact]
    public void AClickAnywhereOnTheSummaryGoesOn()
    {
        var (post, menus, canvas) = Open(items: 1);

        menus.PressClick(post, canvas, 10, 10);

        Assert.Equal(PostCombatScreenMode.Menu, post.Mode);
    }

    [Fact]
    public void ALetterAndEnterTakeTheItemUnderTheCursor()
    {
        var (post, menus, canvas) = TakingItems(3);
        var second = post.LootSession.Items[1];

        menus.PressClick(post, canvas, 3, 2);
        menus.PressKey(post, canvas, Enter, false);

        Assert.DoesNotContain(second, post.LootSession.Items);
        Assert.Equal(2, post.LootSession.Items.Count);
        Assert.Equal(
            ItemDisplayNameService.Format(second),
            ItemDisplayNameService.Format(Assert.Single(post.Party.Current!.Inventory)));
    }

    [Fact]
    public void EscapeLeavesTheItemList()
    {
        var (post, menus, canvas) = TakingItems(3);

        menus.PressKey(post, canvas, Escape, false);

        Assert.Equal(PostCombatScreenMode.Menu, post.Mode);
    }

    [Fact]
    public void UpAndDownChangeTheCharacterAtTheLeaveQuestionAndAClickAnswersIt()
    {
        // eclmenu.pas:947-951.
        var (post, menus, canvas) = Open(items: 1, members: 2);
        Press(post, menus, canvas, Enter);
        Press(post, menus, canvas, 'E');
        Assert.Equal(PostCombatScreenMode.ConfirmLeave, post.Mode);

        menus.PressKey(post, canvas, Down, true);
        menus.Sync(post, canvas);

        Assert.Same(post.Party.Members[1], post.CurrentCharacter);
        menus.PressClick(post, canvas, 5, 24); // "No" of "Yes No"
        Assert.True(post.ReturnRequested);
    }

    [Fact]
    public void TheMenuKeepsItsHighlightAfterAnExtendedKey()
    {
        var (post, menus, canvas) = Open(items: 1, members: 2);
        Press(post, menus, canvas, Enter);

        menus.PressKey(post, canvas, (char)77, true); // Right
        menus.PressKey(post, canvas, Down, true);
        menus.Sync(post, canvas);

        Assert.Equal(1, post.MenuSelection);
    }

    [Fact]
    public void AClickOnARosterMemberSelectsThatMember()
    {
        var (post, menus, canvas) = Open(items: 1, members: 2);
        Press(post, menus, canvas, Enter);

        menus.PressClick(post, canvas, PostCombatCanvasMenus.PanelLeft + 1, PostCombatCanvasMenus.PanelTop + 1);

        Assert.Same(post.Party.Members[1], post.CurrentCharacter);
    }

    private static void Press(PostCombatScreenSession post, PostCombatCanvasMenus menus, IndexedCanvas canvas, char key)
    {
        menus.PressKey(post, canvas, key, false);
        menus.Sync(post, canvas);
    }

    private static (PostCombatScreenSession, PostCombatCanvasMenus, IndexedCanvas) TakingItems(int count)
    {
        var (post, menus, canvas) = Open(count);
        Press(post, menus, canvas, Enter);
        Press(post, menus, canvas, 'T');
        Assert.Equal(PostCombatScreenMode.TakeItem, post.Mode);
        return (post, menus, canvas);
    }

    private static (PostCombatScreenSession, PostCombatCanvasMenus, IndexedCanvas) Open(int items, int members = 1)
    {
        var post = PostCombatScreenSessionTests.CreateWithItems(items, members);
        var canvas = new IndexedCanvas(320, 200);
        var menus = new PostCombatCanvasMenus(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        Assert.True(menus.Sync(post, canvas));
        return (post, menus, canvas);
    }
}
