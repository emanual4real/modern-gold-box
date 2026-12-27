using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK) EffGrantItemEffect 1828-1837 and fxengine.pas CallEffectHandler 229-235.
public sealed class GrantItemEffectTests
{
    private static Item Granting(byte effect, byte special = 0x80) =>
        ResistanceEffectTests.Held(1).With(_w => { _w.Effect = effect; _w.Special = special; });

    [Fact]
    public void ReadyingAnItemAddsItsEffectUntilItIsUnreadied()
    {
        var creature = ResistanceEffectTests.WithEffect(0);
        creature.Character = creature.Character.With(_w => { _w.Effects = []; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);
        var item = Granting(60);

        engine.CallItemHandler(creature, item, false);

        var added = Assert.Single(creature.Character.Effects);
        Assert.Equal((60, 0, 255, 1), ((int)added.Id, (int)added.Duration, (int)added.Strength, (int)added.OnRemove));
        Assert.False(engine.State.HandlerOverrideActive);

        engine.CallItemHandler(creature, item, true);

        Assert.Empty(creature.Character.Effects);
    }

    [Fact]
    public void TheOverrideSendsTheNextCallToTheItemHandlerOnlyOnce()
    {
        var creature = ResistanceEffectTests.WithEffect(0);
        creature.Character = creature.Character.With(_w => { _w.Effects = []; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);
        engine.State.HandlerOverrideActive = true;
        engine.State.OverrideItem = Granting(60);

        engine.CallHandler(13, creature, null, false); // Highlighted would change the armor class

        Assert.Single(creature.Character.Effects);
        var armor = creature.Character.Combat.FrontArmorClass;
        engine.CallHandler(13, creature, null, false);
        Assert.Equal(armor + 2, creature.Character.Combat.FrontArmorClass);
    }

    [Fact]
    public void RemovingAGrantedEffectRunsItsHandler()
    {
        var creature = ResistanceEffectTests.WithEffect(0);
        creature.Character = creature.Character.With(_w => { _w.Effects = []; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);
        var item = Granting(60); // Iron skin: its handler runs on removal (onRemove 1)

        engine.CallItemHandler(creature, item, false);
        var before = creature.Character.Combat.FrontArmorClass;
        engine.CallItemHandler(creature, item, true);

        Assert.Equal(before - 4, creature.Character.Combat.FrontArmorClass);
    }

    [Fact]
    public void AnOverrideWithNoItemJustClears()
    {
        var creature = ResistanceEffectTests.WithEffect(0);
        var engine = ResistanceEffectTests.Engine(false, 1, creature);
        engine.State.HandlerOverrideActive = true;

        engine.CallHandler(13, creature, null, false);

        Assert.False(engine.State.HandlerOverrideActive);
        Assert.Single(creature.Character.Effects);
    }
}
