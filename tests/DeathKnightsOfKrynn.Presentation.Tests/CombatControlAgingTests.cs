using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Presentation;
using Krynn.Core.Combat;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class CombatControlAgingTests
{
    // combat.pas:AgingDeaths (148-178, DKK): each message waits for a key before the next.
    [Fact]
    public void EachAgingMessageWaitsForAKey()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var control = new CombatControl(text, new PartyPanel(text), new HorizontalMenuView(text, new HorizontalMenu()), null!, null!);
        var canvas = new IndexedCanvas(320, 200);
        control.Attach(canvas);
        RoundCreature creature = null!;

        using var steps = control.ShowAging(
        [
            new(AgingPageKind.Window, creature, AgingDeaths.Strain + "Old.  "),
            new(AgingPageKind.Witness, creature, AgingDeaths.NoWitness),
        ]).GetEnumerator();

        for (var page = 0; page < 2; page++)
        {
            Assert.True(steps.MoveNext());
            Assert.True(control.Paging);
            Assert.True(control.Noticing);
            control.PressKey(canvas, '\r', false);
            Assert.False(control.Paging);
        }
        Assert.False(steps.MoveNext());
    }
}
