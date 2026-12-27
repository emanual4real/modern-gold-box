using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): EffSpiritualHammer 874-913 and EffDancing 1165-1168; ids from includes/c_effect.pas.
public sealed class HammerAndDancingTests
{
    private static EffectEngine Engine(params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1])).Effects;
    }

    private static bool IsHammer(Item item) => item.Type == 6 && item.NameIds[2] == 121;

    [Fact]
    public void DancingMakesBothArmorClassesWorseByFour()
    {
        var creature = ResistanceEffectTests.WithEffect(57);
        var (front, rear) = (creature.Character.Combat.FrontArmorClass, creature.Character.Combat.RearArmorClass);

        Engine(creature).TriggerEffect(creature, 57);

        Assert.Equal(front + 4, creature.Character.Combat.FrontArmorClass);
        Assert.Equal(rear + 4, creature.Character.Combat.RearArmorClass);
    }

    [Fact]
    public void AddingTheEffectGivesAPlusOneHammer()
    {
        var creature = ResistanceEffectTests.WithEffect(23);
        var engine = Engine(creature);

        engine.CallHandler(23, creature, creature.Character.Effects[0], false);

        var hammer = Assert.Single(creature.Character.Items, IsHammer);
        Assert.Equal((1, 23, 0x80), ((int)hammer.Plus, (int)hammer.Effect, (int)hammer.Special));
        Assert.Equal([0, 6, 121], hammer.NameIds);
        // The source's search steps past the new hammer, so it is never readied.
        Assert.False(hammer.Equipped);
        Assert.Equal(1, creature.Character.ItemCount);
    }

    [Fact]
    public void ACreatureWithAHammerGetsNoSecond()
    {
        var creature = ResistanceEffectTests.WithEffect(23);
        var engine = Engine(creature);
        engine.CallHandler(23, creature, creature.Character.Effects[0], false);

        engine.CallHandler(23, creature, creature.Character.Effects[0], false);

        Assert.Single(creature.Character.Items, IsHammer);
    }

    [Fact]
    public void AFullPackGetsNoHammer()
    {
        var creature = ResistanceEffectTests.WithEffect(23, Enumerable.Range(0, 16).Select(_ => ResistanceEffectTests.Held(1)).ToArray());
        var engine = Engine(creature);
        creature.Character = creature.Character.With(_w => { _w.Items = creature.Character.Items.Select(item => item.With(_w => { _w.Equipped = false; })).ToArray(); });

        engine.CallHandler(23, creature, creature.Character.Effects[0], false);

        Assert.DoesNotContain(creature.Character.Items, IsHammer);
        Assert.Equal(16, creature.Character.Items.Count);
    }

    [Fact]
    public void RemovingTheEffectTakesTheHammerAway()
    {
        var creature = ResistanceEffectTests.WithEffect(23);
        var engine = Engine(creature);
        engine.CallHandler(23, creature, creature.Character.Effects[0], false);

        engine.CallHandler(23, creature, creature.Character.Effects[0], true);

        Assert.Empty(creature.Character.Items);
        Assert.Equal(0, creature.Character.ItemCount);
    }

    [Fact]
    public void RemovingTheEffectWithNoHammerChangesNothing()
    {
        var creature = ResistanceEffectTests.WithEffect(23, ResistanceEffectTests.Held(1));
        var engine = Engine(creature);

        engine.CallHandler(23, creature, creature.Character.Effects[0], true);

        Assert.Single(creature.Character.Items);
    }
}
