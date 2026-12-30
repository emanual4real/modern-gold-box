using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// viewchar.pas:DisplayChar, PrintMoney, PrintCombatStats and PrintStat (DKK 129-313; CoK 137-319) on a synthetic character.
public sealed class CharacterSheetPanelTests
{
    private sealed class Member : IPartyMember
    {
        public string Name => "Tas";
        public bool InPlay => true;
        public bool ReadyToTrain => false;
        public bool IsOpponent => false;
        public int CurrentHitPoints => 7;
        public int MaximumHitPoints => 12;
        public int ArmorClass => 5;
    }

    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static int At(IndexedCanvas canvas, int column, int row) => canvas[column * 8, row * 8];

    private static CharacterSheetContents Contents(IReadOnlyList<SheetMoney>? money = null, IReadOnlyList<SheetAbility>? abilities = null,
        bool nonPlayer = false) => new()
    {
        Member = new Member(),
        NonPlayer = nonPlayer,
        Status = "Okay",
        Gender = "Male",
        Age = 25,
        Alignment = "Neutral Good",
        Race = "Kender",
        ClassLine = "Fighter",
        Levels = "3",
        Experience = 4000,
        Abilities = abilities ?? [new SheetAbility("STR ", 17, null, false), new SheetAbility("INT ", 9, null, true)],
        Money = money ?? [new SheetMoney("Steel", 120), new SheetMoney("Gems", 0), new SheetMoney("Jewelry", 3)],
        Encumbrance = 456,
        Thac0 = 18,
        Movement = 12,
        Damage = "1d8+2",
    };

    private static (CharacterSheetPanel Sheet, IndexedCanvas Canvas) Draw(CharacterSheetContents contents)
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = Text();
        var sheet = new CharacterSheetPanel(text, new PartyRosterPanel(text));
        sheet.Draw(canvas, contents, InterfaceState.MainMenu);
        return (sheet, canvas);
    }

    [Fact]
    public void TheHeadingFieldsAreWhiteAtTheirPlaces()
    {
        var (_, canvas) = Draw(Contents());

        Assert.Equal(15, At(canvas, 20, 1));
        Assert.Equal(10, At(canvas, 27, 1));
        Assert.Equal(15, At(canvas, 1, 3));
        Assert.Equal(15, At(canvas, 8, 3));
        Assert.Equal(15, At(canvas, 1, 5));
        Assert.Equal(15, At(canvas, 7, 7));
        Assert.Equal(15, At(canvas, 20, 7));
    }

    // PoR OVL19.PAS:114-115: "(NPC)" two columns after the name of a character the computer runs.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 10)]
    public void ANonPlayerCharacterIsMarkedAfterItsName(bool nonPlayer, int color)
    {
        var (_, canvas) = Draw(Contents(nonPlayer: nonPlayer));

        Assert.Equal(color, At(canvas, 6, 1));
    }

    [Fact]
    public void OnlyCoinsAboveZeroAreListedFromRowNine()
    {
        var (_, canvas) = Draw(Contents());

        Assert.Equal(10, At(canvas, 20, 9));
        Assert.Equal(10, At(canvas, 20, 10));
        Assert.Equal(0, At(canvas, 20, 11));
        // The amount ends in column 37 for "120" starting at 35.
        Assert.Equal(10, At(canvas, 37, 9));
    }

    [Fact]
    public void ACoinBoxWithNothingInItIsCleared()
    {
        var (sheet, canvas) = Draw(Contents());

        sheet.PrintMoney(canvas, Contents(money: []));

        Assert.Equal(0, At(canvas, 20, 9));
        Assert.Equal(0, At(canvas, 37, 9));
    }

    [Fact]
    public void AStrengthWithAnExceptionalValueShowsItInBrackets()
    {
        var abilities = new[] { new SheetAbility("STR ", 18, "00", true) };
        var (_, canvas) = Draw(Contents(abilities: abilities));

        Assert.Equal(10, At(canvas, 5, 9));
        Assert.Equal(10, At(canvas, 7, 9));
        Assert.Equal(10, At(canvas, 12, 9));
    }

    [Fact]
    public void AScoreBelowTenStartsInColumnSixAndAnUnchangedOneHasNoStar()
    {
        var abilities = new[] { new SheetAbility("STR ", 9, null, false) };
        var (_, canvas) = Draw(Contents(abilities: abilities));

        Assert.Equal(10, At(canvas, 6, 9));
        Assert.Equal(0, At(canvas, 5, 9));
        Assert.Equal(0, At(canvas, 12, 9));
    }

    [Fact]
    public void ModifyingDrawsAScoreInLightMagenta()
    {
        var (sheet, canvas) = Draw(Contents());

        sheet.PrintStat(canvas, Contents(), 0, true);

        Assert.Equal(13, At(canvas, 5, 9));
    }

    [Fact]
    public void TheCombatNumbersAreRightAligned()
    {
        var (_, canvas) = Draw(Contents());

        Assert.Equal(15, At(canvas, 20, 3));
        Assert.Equal(10, At(canvas, 33, 17));
        Assert.Equal(10, At(canvas, 16, 18));
        Assert.Equal(10, At(canvas, 35, 18));
        Assert.Equal(10, At(canvas, 11, 19));
    }

    // The port's own arrangement, for Pool of Radiance's portrait (user, 2026-12-28).
    [Fact]
    public void ThePortraitArrangementLeavesTheTopRightEmpty()
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = Text();
        var sheet = new CharacterSheetPanel(text, new PartyRosterPanel(text), CharacterSheetLayout.PortraitRight);

        sheet.Draw(canvas, Contents(), InterfaceState.MainMenu);
        sheet.PrintHitPoints(canvas, new Member(), active: true);

        Assert.All(
            from column in Enumerable.Range(27, 13)
            from row in Enumerable.Range(0, 13)
            select At(canvas, column, row),
            color => Assert.Equal(0, color));
        Assert.Equal(15, At(canvas, 1, 2));
        Assert.Equal(15, At(canvas, 1, 6));
        Assert.Equal(15, At(canvas, 1, 8));
        Assert.Equal(10, At(canvas, 13, 9));
    }
}
