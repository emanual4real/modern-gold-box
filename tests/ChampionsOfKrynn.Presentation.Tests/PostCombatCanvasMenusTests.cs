using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// The post-combat menus: the "continue" line (postcbt.pas:326) and the composition of the shared TreasureScreen, whose behavior is
// tested in ModernGoldBox.Presentation.Tests.
public sealed class PostCombatCanvasMenusTests
{
    [Fact]
    public void TheSummaryShowsItsContinueLineHighlighted()
    {
        // postcbt.pas:326; menucore.pas:DisplayOption draws a menu with no capital letter highlighted as a whole.
        var loot = new LootDriver(PostCombatScreenSessionTests.CreateWithItems(1));
        var length = PostCombatScreenSession.ContinuePrompt.Length;
        var bottom = Enumerable.Range(24 * CanvasText.CellSize, CanvasText.CellSize)
            .SelectMany(y => Enumerable.Range(0, length * CanvasText.CellSize).Select(x => loot.Canvas[x, y]));

        Assert.All(bottom, color => Assert.Equal((byte)15, color));
    }

    [Fact]
    public void AClickAnywhereOnTheSummaryGoesOn()
    {
        var loot = new LootDriver(PostCombatScreenSessionTests.CreateWithItems(1));

        loot.Click(10, 10);

        Assert.Equal(PostCombatScreenMode.Treasure, loot.Post.Mode);
        Assert.True(loot.Menus.Active);
    }

    [Fact]
    public void AnItemTakenFromTheListGoesToTheCurrentCharacter()
    {
        var loot = new LootDriver(PostCombatScreenSessionTests.CreateWithItems(3));
        var second = loot.Post.LootSession.Items[1];
        loot.Type("\rT");
        Assert.Equal((1, 1, 38, 22), loot.Menus.ListWindow);

        loot.Extended(80);
        loot.Press('\r');

        Assert.DoesNotContain(second, loot.Post.LootSession.Items);
        Assert.Equal(2, loot.Post.LootSession.Items.Count);
        Assert.Single(loot.Post.Party.Current!.Inventory);
    }

    [Fact]
    public void AClickOnARosterMemberSelectsThatMember()
    {
        var loot = new LootDriver(PostCombatScreenSessionTests.CreateWithItems(1, members: 2));
        loot.Press('\r');

        loot.Click(PostCombatScreenSession.RosterLeft + 1, PostCombatScreenSession.RosterTop + 1);

        Assert.Same(loot.Post.Party.Members[1], loot.Post.CurrentCharacter);
    }

    [Fact]
    public void UpAndDownChangeTheCharacterAtTheLeaveQuestionAndAClickAnswersIt()
    {
        // eclmenu.pas:947-951.
        var loot = new LootDriver(PostCombatScreenSessionTests.CreateWithItems(1, members: 2));
        loot.Type("\rE");

        loot.Extended(80);

        Assert.Same(loot.Post.Party.Members[1], loot.Post.CurrentCharacter);
        loot.Click(5, 24); // "No" of "Yes No"
        Assert.True(loot.Post.ReturnRequested);
    }
}

// Drives a post-combat screen as the host does: each input, then the menus of the new mode.
internal sealed class LootDriver
{
    public LootDriver(PostCombatScreenSession post)
    {
        Post = post;
        Sync();
    }

    public PostCombatScreenSession Post { get; }

    public PostCombatCanvasMenus Menus { get; } = new(new CanvasText(new byte[CanvasText.GlyphCount * 8]));

    public IndexedCanvas Canvas { get; } = new(320, 200);

    public void Sync() => Menus.Sync(Post, Canvas);

    public void Press(char key)
    {
        Menus.PressKey(Post, Canvas, key, false);
        Sync();
    }

    public void Type(string keys)
    {
        foreach (var key in keys)
        {
            Press(key);
        }
    }

    public void Extended(int key)
    {
        Menus.PressKey(Post, Canvas, (char)key, true);
        Sync();
    }

    public void Click(int column, int row)
    {
        Menus.PressClick(Post, Canvas, column, row);
        Sync();
    }
}
