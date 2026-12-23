using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Import;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Import;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from fxengine.pas (DKK) lines 587-675 and charhlp.pas
// lines 1323-1351.
public sealed class CombatRollsTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void ANaturalOneFailsAndANaturalTwentySucceeds(int roll, bool expected)
    {
        var save = Rolls(roll).RollSavingThrow(Character(saves: 99), 0, 0, _ => 1);

        Assert.Equal(expected, save);
    }

    [Fact]
    public void DancingMakesTheRollAOne()
    {
        var dancer = Character(saves: 2).With(_w => { _w.Effects = [new Effect((byte)EffectKind.Dancing, 10, 0, 0)]; });

        Assert.False(Rolls(20).RollSavingThrow(dancer, 0, 0, _ => 1));
    }

    [Theory]
    [InlineData(10, 15, true)]    // 10 + bonus 2 + modifier 3 = 15 reaches 15
    [InlineData(9, 15, false)]
    public void TheRollPlusTheBonusesMustReachTheSave(int roll, int save, bool expected)
    {
        var character = Character(saves: (byte)save, saveBonus: 2);

        Assert.Equal(expected, Rolls(roll).RollSavingThrow(character, 0, 3, _ => 1));
    }

    // fxengine.pas:645-651: phase 0 lowers a mage's modifier by one, phase 2 raises it.
    [Fact]
    public void AMageOfARobeOrderFollowsTheMoon()
    {
        var mage = Character(saves: 10);
        mage = mage.With(_w => {
            _w.Identity = mage.Identity.With(_w => { _w.RobeOrder = 2; });
            _w.Progression = mage.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 0, 0, 5, 0, 0]; });
         });

        Assert.False(Rolls(10).RollSavingThrow(mage, 0, 0, _ => 0));
        Assert.True(Rolls(10).RollSavingThrow(mage, 0, 0, _ => 1));
        Assert.False(Rolls(9).RollSavingThrow(mage, 0, 0, _ => 1));
        Assert.True(Rolls(9).RollSavingThrow(mage, 0, 0, _ => 2));
    }

    // SOURCE DEFECT kept: fxengine.pas:645 stores the sum in a byte.
    [Fact]
    public void ANegativeTotalWrapsAndPasses()
    {
        var cursed = Character(saves: 15, saveBonus: -5);

        Assert.True(Rolls(2).RollSavingThrow(cursed, 0, 0, _ => 1));
    }

    [Theory]
    [InlineData(1, 50, false)]
    [InlineData(20, 0, true)]        // 20 counts as 100
    [InlineData(10, 50, false)]      // 10 + 50 = 60, not above armor class 0 (stored 60)
    [InlineData(11, 50, true)]
    public void AnAttackRollWithNoAttackerBeatsTheArmorClass(int roll, byte target, bool expected)
    {
        var defender = Character(saves: 0);

        Assert.Equal(expected, Rolls(roll).AttackRollNoAttacker(defender, target));
    }

    [Theory]
    [InlineData(10, 4, 6, CreatureStatus.Okay, true)]
    [InlineData(10, 10, 0, CreatureStatus.Unconscious, false)]
    [InlineData(10, 15, 0, CreatureStatus.Dying, false)]
    [InlineData(10, 20, 0, CreatureStatus.Dead, false)]
    public void DamageLeavesTheCharacterUpUnconsciousDyingOrDead(
        int hitPoints, byte damage, int expectedHitPoints, CreatureStatus expected, bool enabled)
    {
        var character = Character(saves: 0).With(_w => {
            _w.HitPoints = Character(saves: 0).HitPoints.With(_w => { _w.Current = (byte)hitPoints; });
         });

        var hurt = character;
        CombatRolls.InflictDamage(hurt, damage);

        Assert.Equal(expected, hurt.Status);
        Assert.Equal(expectedHitPoints, hurt.HitPoints.Current);
        Assert.Equal(enabled, hurt.Enabled);
    }

    // charhlp.pas:1334: an animated creature brought to 0 hit points is destroyed.
    [Fact]
    public void AnAnimatedCreatureAtZeroIsDead()
    {
        var zombie = Character(saves: 0).With(_w => { _w.Status = CreatureStatus.Animated; });
        zombie = zombie.With(_w => { _w.HitPoints = zombie.HitPoints.With(_w => { _w.Current = 5; }); });

        CombatRolls.InflictDamage(zombie, 5);
        Assert.Equal(CreatureStatus.Dead, zombie.Status);
    }

    internal static CombatRolls Rolls(params int[] rolls) => new(new Scripted(rolls));

    internal static DeathKnightsCharacter Character(byte saves, sbyte saveBonus = 0)
    {
        var character = new ChampionsCharacterImporter()
            .ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        return character.With(_w => {
            _w.Enabled = true;
            _w.Status = CreatureStatus.Okay;
            _w.Effects = [];
            _w.Identity = character.Identity.With(_w => { _w.RobeOrder = 0; });
            _w.Progression = character.Progression.With(_w => { _w.ClassLevels = [0, 0, 5, 0, 0, 0, 0, 0]; });
            _w.Combat = character.Combat.With(_w => {
                _w.SavingThrows = [saves, saves, saves, saves, saves];
                _w.SaveBonus = saveBonus;
                _w.FrontArmorClass = 0;
             });
         });
    }

    /// <summary>Returns the listed numbers in turn, the last one for ever, kept inside the asked range.</summary>
    internal sealed class Scripted(int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(values[Math.Min(index++, values.Length - 1)], minimumInclusive, maximumInclusive);
    }
}
