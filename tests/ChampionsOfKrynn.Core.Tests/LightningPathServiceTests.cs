using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1835-1911 LightningPath called directly. Spell-level
/// behaviour is in <see cref="LightningBoltSpellTests"/>.
/// </summary>
public sealed class LightningPathServiceTests
{
    private static readonly SpellDefinition Spell =
        KnownSpellDefinitions.All.Single(
            definition => definition.Id == new SpellId(SpellKind.LightningBolt));

    [Fact]
    public void SparesTheAimedCreatureAndStrikesTheNext()
    {
        // Line 1855: prevCr starts as the creature on the aimed cell.
        var caster = Combatant(1, new(0, 0), CombatSide.Player);
        var target = Combatant(2, new(1, 0), CombatSide.Enemy);
        var beyond = Combatant(3, new(2, 0), CombatSide.Enemy);
        var session = new CombatSession(
            [caster, target, beyond],
            new FixedRandom(1));

        var result = new LightningPathService(new FixedRandom(1)).Execute(
            session,
            caster,
            Spell,
            casterLevel: 1,
            target.Position,
            boltLength: 3,
            damage: 20,
            saveType: 4,
            elementMask: 0x0C,
            bounce: false);

        Assert.Single(result.Hits);
        Assert.Same(beyond, result.Hits[0].Target);
        Assert.Equal(0, beyond.Character.CurrentHitPoints);
        Assert.Equal(10, target.Character.CurrentHitPoints);
        Assert.Equal(0, result.Bounces);
    }

    [Fact]
    public void NothingHappensWhenTheTargetIsTheCasterCell()
    {
        // Line 1861.
        var caster = Combatant(1, new(5, 5), CombatSide.Player);
        var session = new CombatSession([caster], new FixedRandom(1));

        var result = new LightningPathService(new FixedRandom(1)).Execute(
            session,
            caster,
            Spell,
            casterLevel: 1,
            caster.Position,
            boltLength: 7,
            damage: 20,
            saveType: 4,
            elementMask: 0x0C,
            bounce: true);

        Assert.Empty(result.Hits);
        Assert.Equal(10, caster.Character.CurrentHitPoints);
    }

    private static CombatantState Combatant(
        int id,
        CombatPosition position,
        CombatSide side) =>
        new(
            new Character(
                new(
                    new(id),
                    $"C{id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 20,
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) :
        IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
