using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

// viewchar.pas:598-602 and fxengine.pas:286-287 call an item effect's
// handler with removed True when the item comes off. These handlers ignore
// the flag, so they run outside combat too (effhndlr.pas:767-781, 860-873,
// 879-888, 900-906, 1004-1013, 1579-1597, 1922-1928).
public sealed class NoncombatItemRemovalTests
{
    [Theory]
    [InlineData(3)]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(18)]
    [InlineData(28)]
    [InlineData(71)]
    [InlineData(95)]
    public void HandlesTheFlaggedLeftovers(byte id)
    {
        Assert.True(NoncombatItemRemoval.Handles(EffectId.FromChampions(id)));
    }

    [Theory]
    [InlineData(117)]
    [InlineData(23)]
    [InlineData(1)]
    public void LeavesEveryOtherEffect(byte id)
    {
        Assert.False(NoncombatItemRemoval.Handles(EffectId.FromChampions(id)));
    }

    [Fact]
    public void SlowPoisonHitAddsAFreshPoisonAndOnePointOfDamage()
    {
        var wielder = CreateCharacter();
        wielder.CurrentHitPoints = 10;

        var messages = NoncombatItemRemoval.Apply(
            wielder,
            Removal(KnownEffectIds.PoisonDamage, 7),
            null);

        var poison = Assert.Single(wielder.Effects);
        Assert.Equal(KnownEffectIds.PoisonDamage, poison.Id);
        Assert.Equal(10, poison.Duration);
        Assert.Equal(7, poison.Strength);
        Assert.Equal(9, wielder.CurrentHitPoints);
        Assert.Equal(
            "takes 1 point of damage from Magic",
            Assert.Single(messages).Text);
    }

    [Fact]
    public void SlowPoisonHitAtOneHitPointAddsThePoisonWithoutDamage()
    {
        // effhndlr.pas:882: the damage needs hpCur > 1.
        var wielder = CreateCharacter();
        wielder.CurrentHitPoints = 1;

        var messages = NoncombatItemRemoval.Apply(
            wielder,
            Removal(KnownEffectIds.PoisonDamage, 7),
            null);

        Assert.True(wielder.HasEffect(KnownEffectIds.PoisonDamage));
        Assert.Equal(1, wielder.CurrentHitPoints);
        Assert.Empty(messages);
    }

    [Fact]
    public void ReviveAsMadRevivesADownWielderAndKeepsAnotherEffect13()
    {
        var wielder = CreateCharacter();
        wielder.Status = CreatureStatus.Dead;
        wielder.InPlay = false;
        wielder.CurrentHitPoints = 0;
        wielder.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        wielder.AddEffect(new(KnownEffectIds.ReviveAsMad, 0, 255, 0));

        var messages = NoncombatItemRemoval.Apply(
            wielder,
            Removal(KnownEffectIds.ReviveAsMad, 255),
            null);

        Assert.Equal(CreatureStatus.Okay, wielder.Status);
        Assert.True(wielder.InPlay);
        Assert.Equal(20, wielder.CurrentHitPoints);
        Assert.True(wielder.HasEffect(KnownEffectIds.Animated));
        Assert.True(wielder.HasEffect(KnownEffectIds.ReviveAsMad));
        Assert.All(wielder.Spells.Memorized, slot => Assert.Null(slot));
        Assert.Equal("goes mad!", Assert.Single(messages).Text);
    }

    [Fact]
    public void ReviveAsMadLeavesAnOkayWielderAlone()
    {
        var wielder = CreateCharacter();
        wielder.CurrentHitPoints = 10;

        var messages = NoncombatItemRemoval.Apply(
            wielder,
            Removal(KnownEffectIds.ReviveAsMad, 255),
            null);

        Assert.Equal(10, wielder.CurrentHitPoints);
        Assert.Empty(wielder.Effects);
        Assert.Empty(messages);
    }

    [Theory]
    [InlineData(255, false)]
    [InlineData(1, true)]
    public void SticksToSnakesRemovesAnotherNodeWhenNotAboveTheAttacksLeft(
        byte strength,
        bool removed)
    {
        // penalty = curAtt[1] + curAtt[2] = 2 + 1.
        var wielder = CreateCharacter();
        wielder.Runtime.SetCurrentProfile(0, 2, 0, 0, 0);
        wielder.Runtime.SetCurrentProfile(1, 1, 0, 0, 0);
        wielder.AddEffect(new(KnownEffectIds.SticksToSnakes, 5, 200, 0));

        var messages = NoncombatItemRemoval.Apply(
            wielder,
            Removal(KnownEffectIds.SticksToSnakes, strength),
            null);

        Assert.Equal(
            removed,
            !wielder.HasEffect(KnownEffectIds.SticksToSnakes));
        Assert.Equal("is fighting with snakes", Assert.Single(messages).Text);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(95)]
    public void ElfResistancesSpendAHundredSidedDie(byte id)
    {
        var random = new SequenceRandom(57);

        var messages = NoncombatItemRemoval.Apply(
            CreateCharacter(),
            Removal(EffectId.FromChampions(id), 0),
            random);

        Assert.Equal(1, random.Consumed);
        Assert.Empty(messages);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void MirrorImageLosesAnImageOnARollAboveOne(
        int roll,
        bool printed)
    {
        // strength 32: RollDice(1, 32 div 16 + 1) is 1..3.
        var random = new SequenceRandom(roll);

        var messages = NoncombatItemRemoval.Apply(
            CreateCharacter(),
            Removal(KnownEffectIds.MirrorImage, 32),
            random);

        Assert.Equal(1, random.Consumed);
        Assert.Equal(
            printed ? ["lost an image"] : [],
            messages.Select(message => message.Text));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ReflectSpellPrintsOnlyOnAOne(int roll, bool printed)
    {
        var random = new SequenceRandom(roll);

        var messages = NoncombatItemRemoval.Apply(
            CreateCharacter(),
            Removal(KnownEffectIds.ReflectSpell, 0),
            random);

        Assert.Equal(
            printed ? ["reflects the spell"] : [],
            messages.Select(message => message.Text));
    }

    [Fact]
    public void WithoutDiceTheDieHandlersDoNothing()
    {
        var wielder = CreateCharacter();

        Assert.Empty(NoncombatItemRemoval.Apply(
            wielder,
            Removal(KnownEffectIds.MirrorImage, 255),
            null));
        Assert.Empty(NoncombatItemRemoval.Apply(
            wielder,
            Removal(KnownEffectIds.ReflectSpell, 0),
            null));
    }

    private static EffectRemovalResult Removal(EffectId id, byte strength) =>
        new(true, new(id, 0, strength, 1), true, true);

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(
                new(1),
                "Wielder",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Consumed => index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            var value = values[index++];
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }
    }
}
