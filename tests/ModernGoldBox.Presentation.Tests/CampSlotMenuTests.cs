using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// CoK saveload.pas:715-731 and DKK 836-860: the Save question offers A to J; Escape leaves; another extended key asks again.
public sealed class CampSlotMenuTests
{
    [Theory]
    [InlineData((byte)0, 'A')]
    [InlineData((byte)9, 'J')]
    public void AnOrdinalIsASlotLetter(byte ordinal, char letter)
    {
        Assert.Equal(letter, CampSlotMenu.Answer(ordinal, false, out var leave));
        Assert.False(leave);
    }

    [Fact]
    public void EscapeLeavesWithoutASlot()
    {
        Assert.Null(CampSlotMenu.Answer(27, true, out var leave));
        Assert.True(leave);
    }

    [Fact]
    public void AnotherExtendedKeyAsksAgain()
    {
        Assert.Null(CampSlotMenu.Answer(75, true, out var leave));
        Assert.False(leave);
    }

    [Fact]
    public void TheMenuOpensOnSlotAWithAllTenSlots()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(new CanvasText(new byte[CanvasText.GlyphCount * 8]), new HorizontalMenu());

        CampSlotMenu.OpenSave(view, canvas);

        Assert.True(view.IsOpen);
        Assert.Equal((byte?)0, view.PressKey(canvas, 'A', false));
        CampSlotMenu.OpenSave(view, canvas);
        Assert.Equal((byte?)9, view.PressKey(canvas, 'J', false));
    }
}
