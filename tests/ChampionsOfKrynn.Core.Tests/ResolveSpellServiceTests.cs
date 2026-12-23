using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ResolveSpellServiceTests
{
    [Fact]
    public void ResolvesTargetsForwardAndAppliesExplicitEffectState()
    {
        var caster = CreateCombatant(1, CombatSide.Player);
        var first = CreateCombatant(2, CombatSide.Enemy);
        var second = CreateCombatant(3, CombatSide.Enemy);
        var firstExisting = new ActiveEffect(
            KnownEffectIds.Paralyzed,
            1,
            1,
            0);
        second.Character.AddEffect(firstExisting);

        var result = new ResolveSpellService(new FixedRandom(1))
            .Resolve(
                caster,
                new(SpellKind.HoldPersonCleric),
                [first, second],
                effectStrength: 7,
                onRemove: true,
                targetMessage: "is held");

        Assert.Equal([first, second], result.Applications.Select(
            application => application.Target));
        Assert.All(result.Applications, application =>
        {
            Assert.True(application.EffectApplied);
            Assert.Equal((byte)7, application.Strength);
        });
        Assert.Equal(
            1,
            second.Character.Effects.Single(
                effect => effect.Id == KnownEffectIds.Paralyzed).OnRemove);
        Assert.Single(
            second.Character.Effects,
            effect => effect.Id == KnownEffectIds.Paralyzed);
    }

    [Fact]
    public void SuccessfulTypeOneSaveNegatesDamageAndEffect()
    {
        var target = CreateCombatant(2, CombatSide.Enemy);
        target.Character.CurrentHitPoints = 20;
        var service = new ResolveSpellService(new FixedRandom(20));

        var result = service.Resolve(
            CreateCombatant(1, CombatSide.Player),
            new(SpellKind.HoldPersonCleric),
            [target],
            damage: 9);

        var application = Assert.Single(result.Applications);
        Assert.True(application.Saved);
        Assert.Equal(0, application.DamageApplied);
        Assert.False(application.EffectApplied);
        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void SuccessfulTypeTwoSaveHalvesDamage()
    {
        var target = CreateCombatant(2, CombatSide.Enemy);
        target.Character.CurrentHitPoints = 20;

        var application = Assert.Single(
            new ResolveSpellService(new FixedRandom(20))
                .Resolve(
                    CreateCombatant(1, CombatSide.Player),
                    new(SpellKind.Fireball),
                    [target],
                    damage: 9)
                .Applications);

        Assert.True(application.Saved);
        Assert.Equal(4, application.DamageApplied);
    }

    [Fact]
    public void FixedRangeMissPersistsSavedZeroDamageToLaterTargets()
    {
        var first = CreateCombatant(2, CombatSide.Enemy);
        var second = CreateCombatant(3, CombatSide.Enemy);
        var attacks = 0;

        var result = new ResolveSpellService(
            new FixedRandom(1),
            (_, _) =>
            {
                attacks++;
                return attacks != 1;
            })
            .Resolve(
                CreateCombatant(1, CombatSide.Player),
                new(SpellKind.CauseLightWounds),
                [first, second],
                damage: 8,
                elementMask: 0x04);

        Assert.Collection(
            result.Applications,
            application =>
            {
                Assert.False(application.AttackHit);
                Assert.True(application.Saved);
                Assert.Equal(0, application.DamageApplied);
            },
            application =>
            {
                Assert.True(application.AttackHit);
                Assert.Equal(0, application.DamageApplied);
            });
        Assert.Equal(0, result.ElementMask);
    }

    [Fact]
    public void NoTargetsPreservesActiveElementMask()
    {
        var result = new ResolveSpellService(new FixedRandom(1))
            .Resolve(
                CreateCombatant(1, CombatSide.Player),
                new(SpellKind.BlessCleric),
                [],
                damage: 1,
                elementMask: 0x20);

        Assert.Equal(0x20, result.ElementMask);
        Assert.Empty(result.Applications);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatSide side) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Cleric,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 20,
                MaximumHitPoints = 20,
            },
            side,
            new(id, 1),
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
