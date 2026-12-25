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
}
