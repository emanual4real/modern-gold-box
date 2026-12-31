using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

/// <summary>DKK charhlp.pas:CombatPrintCreatureInfo: the weapon's name in a window of columns 23 to 38, then the state under it.</summary>
public sealed class CombatCreaturePanelTests
{
    private sealed class Member : IPartyMember
    {
        public string Name => "Sturm";
        public bool InPlay => true;
        public bool ReadyToTrain => false;
        public bool IsOpponent => false;
        public int ArmorClass => 50;
        public int CurrentHitPoints => 8;
        public int MaximumHitPoints => 8;
    }

    // Whether anything is written in a text row of the panel.
    private static bool Written(IndexedCanvas canvas, int row) =>
        Enumerable.Range(23 * 8, 16 * 8).Any(x => Enumerable.Range(row * 8, 8).Any(y => canvas[x, y] != 0));

    private static IndexedCanvas Print(string weapon)
    {
        var text = new CanvasText(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());
        var canvas = new IndexedCanvas(320, 200);
        CombatCreaturePanel.Print(canvas, text, new PartyRosterPanel(text), new Member(), weapon, "(Casting)");
        return canvas;
    }

    [Fact]
    public void AShortWeaponNameLeavesTheStateTwoRowsBelow()
    {
        var canvas = Print("Long Sword");

        Assert.Equal((true, false, true), (Written(canvas, 7), Written(canvas, 8), Written(canvas, 9)));
    }

    [Fact]
    public void ALongWeaponNameWrapsAndMovesTheStateDown()
    {
        var canvas = Print("Fine Composite Long Bow +1");

        Assert.Equal((true, true, false, true), (Written(canvas, 7), Written(canvas, 8), Written(canvas, 9), Written(canvas, 10)));
    }
}
