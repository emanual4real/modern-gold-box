using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class CombatControlMagicTests
{
    // combatai.pas:510-514 (DKK): Alt-M flips GDVars.magicOn and prints which; the fight waits out the message's delay.
    [Fact]
    public void TogglingMagicFlipsTheSharedSettingAndShowsAMessage()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var magic = new QuickFightMagic();
        var control = new CombatControl(text, new PartyPanel(text), new HorizontalMenuView(text, new HorizontalMenu()), null!, null!)
        {
            QuickFightMagic = magic,
        };
        var canvas = new IndexedCanvas(320, 200);

        control.ToggleMagic(canvas);
        Assert.True(magic.IsOn);
        Assert.True(control.Noticing);

        control.ToggleMagic(canvas);
        Assert.False(magic.IsOn);
    }

    // combat.pas:408 and 446-448 (DKK): the two rows of the combat menu are gone when "continue battle?" is asked.
    [Fact]
    public void ContinueBattleLeavesNothingOfTheCombatMenu()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        Array.Fill(font, (byte)0xFF);
        var text = new CanvasText(font);
        var control = new CombatControl(text, new PartyPanel(text), new HorizontalMenuView(text, new HorizontalMenu()), null!, null!);
        var canvas = new IndexedCanvas(320, 200);
        control.Attach(canvas);
        text.DisplayString(canvas, 0, 23, 10, 0, new string('M', 40));

        using var asking = control.ContinueBattle(_ => { }).GetEnumerator();
        Assert.True(asking.MoveNext());

        Assert.All(canvas.Pixels.Skip(23 * 8 * 320).Take(8 * 320), pixel => Assert.Equal(0, pixel));
    }

    // combat.pas:446-448 (DKK): "no" ends the fight, which the screen then leaves without its hold on the last turn.
    [Theory]
    [InlineData('n', true)]
    [InlineData('y', false)]
    public void AnsweringNoMarksTheFightEndedByThePlayer(char key, bool ended)
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var control = new CombatControl(text, new PartyPanel(text), new HorizontalMenuView(text, new HorizontalMenu()), null!, null!);
        var canvas = new IndexedCanvas(320, 200);
        control.Attach(canvas);
        using var asking = control.ContinueBattle(_ => { }).GetEnumerator();
        Assert.True(asking.MoveNext());

        control.PressKey(canvas, key, false);

        Assert.False(asking.MoveNext());
        Assert.Equal(ended, control.EndedByPlayer);
    }
}
