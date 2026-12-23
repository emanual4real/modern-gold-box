using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// chargen.pas:1811-1816 repeats viewchar.pas:SpellMenu(4, 4, ...);
/// magic.pas:SpellSelection(4) (lines 489-540) answers it through
/// menucore.pas:MenuVertical (lines 640-731).
/// </summary>
public sealed class LevelUpSpellMenuSessionTests
{
    [Fact]
    public void AnEmptyListShowsNoMenu()
    {
        // viewchar.pas:1149-1150: GenerateSpellList(4) builds nothing
        // when no slot is free (magic.pas:749-760), so SpellMenu returns 0
        // and chargen.pas:1814 stops asking.
        var mage = CreateMage();

        Assert.Null(LevelUpSpellMenuSession.Begin(mage));
    }

    [Fact]
    public void TheListIsTheUnknownLevelOneSpellsUnderTheirHeading()
    {
        // magic.pas:749-760 with robeOrder 1: knownSpellTable level 1,
        // less the spells already known; AddSpellToList puts a heading
        // before each level (lines 655-660, 774-785).
        var session = Begin(known: [11, 15], levels: [1]);

        var menu = session.Menu.Members;
        Assert.True(menu[0].IsLabel);
        Assert.Equal(7, menu.Count);
        Assert.All(menu.Skip(1), member => Assert.False(member.IsLabel));
        Assert.All(menu.Skip(1), member => Assert.StartsWith("  ", member.Text));
    }

    [Fact]
    public void TheCommandRowIsLearnWithNoExit()
    {
        // magic.pas:509 titles type 4 'Learn'; line 521 sets addExit
        // False for it; the prompt is 'Choose Spell: ' (line 514).
        var session = Begin(known: [], levels: [1]);

        Assert.Equal("Learn", session.Commands.Text);
        Assert.Equal("Choose Spell: ", LevelUpSpellMenuSession.Query);
        Assert.Equal("Spells to Choose", LevelUpSpellMenuSession.Title);
    }

    [Fact]
    public void EnterLearnsTheHighlightedSpell()
    {
        // menucore.pas:362-366 returns the highlighted option's hotkey, L;
        // magic.pas:524-531 counts the spells before the highlight.
        // SOURCE DEFECT: the menu opens on the page's last line
        // (menucore.pas:668-669, see LabeledVerticalMenuTests), the last
        // level-1 spell for the robe order 1 table: 21.
        var session = Begin(known: [11, 15], levels: [1]);

        Assert.Equal(21, Chosen(session, MenuKey.Enter));
    }

    [Fact]
    public void UpAndDownMoveTheHighlightWithoutChoosing()
    {
        // menucore.pas:698-699: extended Up and Down move one line.
        var session = Begin(known: [11, 15], levels: [1]);

        Assert.Null(session.HandleKey(MenuKey.Up));
        Assert.Equal(19, Chosen(session, MenuKey.Enter));

        Assert.Null(session.HandleKey(MenuKey.Down));
        Assert.Equal(21, Chosen(session, MenuKey.Enter));
    }

    [Theory]
    [InlineData('l')]
    [InlineData('L')]
    public void TheLetterLChoosesTheHighlightedSpell(char letter)
    {
        // menucore.pas:398-411 highlights the option with that hotkey and
        // ends the menu with it.
        var session = Begin(known: [11, 15], levels: [1]);

        Assert.Equal(
            21,
            Chosen(session, MenuKey.Character(letter)));
    }

    [Fact]
    public void KeypadDigitsActAsArrowKeys()
    {
        // menucore.pas:416-421: the menu is reinterpreted (reinterpret
        // True, line 692); 8 is Up (gdconsts.pas digitScanCodes).
        var session = Begin(known: [11, 15], levels: [1]);

        Assert.Null(session.HandleKey(MenuKey.Character('8')));
        Assert.Equal(19, Chosen(session, MenuKey.Enter));
    }

    [Fact]
    public void EscapeChoosesNothingAndTheMenuStaysUp()
    {
        // menucore.pas:272-276, 710-717: Escape ends MenuVertical with
        // NONE, SpellSelection returns 0 (line 533) and chargen.pas:1813
        // -1814 asks again until a spell is chosen.
        var session = Begin(known: [11, 15], levels: [1]);
        session.HandleKey(MenuKey.Up);

        Assert.Null(session.HandleKey(MenuKey.Escape));

        Assert.Equal(19, Chosen(session, MenuKey.Enter));
    }

    [Fact]
    public void SpaceIsIgnored()
    {
        // menucore.pas:398-400 ends MenuHorizontal with ' '; MenuVertical
        // returns it and SpellSelection's loop (lines 519-521) asks again.
        var session = Begin(known: [11, 15], levels: [1]);

        Assert.Null(session.HandleKey(MenuKey.Space));
    }

    [Fact]
    public void ALongListPagesWithNextAndPrev()
    {
        // 8 + 3 + 6 + 7 spells and four headings: 28 members in an
        // 18-row window. menucore.pas:685-693 offers Next while later
        // members remain and Prev past the leading labels; N and P turn
        // the page (lines 704-705).
        var session = Begin(known: [], levels: [1, 2, 3, 4]);
        Assert.Equal(28, session.Menu.Members.Count);
        Assert.Equal("Learn Next", session.Commands.Text);

        Assert.Null(session.HandleKey(MenuKey.Character('n')));
        Assert.Equal(10, session.Menu.FirstVisible);
        Assert.Equal("Learn Prev", session.Commands.Text);

        Assert.Null(session.HandleKey(MenuKey.Character('p')));
        Assert.Equal(0, session.Menu.FirstVisible);
        Assert.Equal("Learn Next", session.Commands.Text);
    }

    [Fact]
    public void PageKeysOnlyTurnWhenThePageExists()
    {
        // menucore.pas:700-701: Page Up needs a previous page, Page Down
        // a next one.
        var session = Begin(known: [], levels: [1, 2, 3, 4]);

        session.HandleKey(MenuKey.Scan(MenuScanCode.PageUp));
        Assert.Equal(0, session.Menu.FirstVisible);
        session.HandleKey(MenuKey.Scan(MenuScanCode.PageDown));
        Assert.Equal(10, session.Menu.FirstVisible);
    }

    private static int? Chosen(
        LevelUpSpellMenuSession session,
        MenuKey key) =>
        session.HandleKey(key)?.ChampionsNumber;

    private static LevelUpSpellMenuSession Begin(
        int[] known,
        int[] levels)
    {
        var mage = CreateMage();
        foreach (var spell in known)
        {
            mage.Spells.SetKnown(SpellId.FromChampions((byte)spell), true);
        }
        foreach (var level in levels)
        {
            mage.SpellSlots.Set(3, (byte)level, 1);
        }
        return LevelUpSpellMenuSession.Begin(mage)!;
    }

    private static Character CreateMage()
    {
        var character = new Character(
            new(
                new(1),
                "Mage",
                Race.Human,
                CharacterClass.Mage,
                0,
                0)
            {
                RobeOrder = 1,
            },
            new(),
            new());
        character.Progression.SetClassLevel(5, 1);
        return character;
    }
}
