using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SavingThrowServiceTests
{
    [Fact]
    public void NaturalOneAlwaysFails()
    {
        var result = new SavingThrowService(new FixedRandom(1))
            .Roll(CreateCharacter(), 0);

        Assert.False(result.Saved);
    }

    [Fact]
    public void NaturalTwentyAlwaysSucceeds()
    {
        var result = new SavingThrowService(new FixedRandom(20))
            .Roll(CreateCharacter(), 0);

        Assert.True(result.Saved);
    }

    [Fact]
    public void ProtectionFromEvilAddsBonusAgainstEvilAttacker()
    {
        // effhndlr.pas:809-816; fxengine.pas:607-610.
        var target = CreateCharacter();
        target.SavingThrows.Set(0, 12);
        target.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));
        var attacker = CreateCharacter(2);

        var result = new SavingThrowService(new FixedRandom(10))
            .Roll(target, 0, opposingCharacter: attacker);

        Assert.True(result.Saved);
        Assert.Equal(12, result.AdjustedRoll);
    }

    [Fact]
    public void DuplicateShieldEffectsAddOneSaveOnce()
    {
        // fxengine.pas:607-610,432-437 and effhndlr.pas:892-896.
        var character = CreateCharacter();
        character.SavingThrows.Set(0, 12);
        character.AddEffect(new(KnownEffectIds.Shield, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Shield, 0, 1, 0));

        var result = new SavingThrowService(new FixedRandom(10)).Roll(character, 0);

        Assert.False(result.Saved);
        Assert.Equal(11, result.AdjustedRoll);
    }

    [Fact]
    public void ShieldRaisesArmorClassToThreeWhenSaving()
    {
        // fxengine.pas:432 triggers effect 17; effhndlr.pas:892-895
        // raises acCur[0] below 57 to 57 (armor class 3).
        var character = CreateCharacter();
        character.Runtime.FrontArmorClass = 7;
        character.AddEffect(new(KnownEffectIds.Shield, 0, 1, 0));

        new SavingThrowService(new FixedRandom(10)).Roll(character, 0);

        Assert.Equal(3, character.Runtime.FrontArmorClass);
    }

    [Fact]
    public void ShieldKeepsBetterArmorClassWhenSaving()
    {
        var character = CreateCharacter();
        character.Runtime.FrontArmorClass = 1;
        character.AddEffect(new(KnownEffectIds.Shield, 0, 1, 0));

        new SavingThrowService(new FixedRandom(10)).Roll(character, 0);

        Assert.Equal(1, character.Runtime.FrontArmorClass);
    }

    [Fact]
    public void ConditionTwelveAppliesElementalModifiersAfterImmunity()
    {
        // fxengine.pas:432-437: 99 sets 100 before 54's Fire-save modifier.
        var character = CreateCharacter();
        character.AddEffect(new(
            KnownEffectIds.ImmuneParalysisPoison,
            0,
            1,
            0));
        character.AddEffect(new(
            KnownEffectIds.ColdVulnerable,
            0,
            1,
            0));

        var result = new SavingThrowService(new FixedRandom(10))
            .Roll(
                character,
                0,
                element: DamageElement.Fire);

        Assert.Equal(102, result.AdjustedRoll);
    }

    [Fact]
    public void ConditionTwelveAppliesResistanceThenVulnerability()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.ResistCold, 0, 1, 0));
        character.AddEffect(new(
            KnownEffectIds.FireVulnerable,
            0,
            1,
            0));

        var result = new SavingThrowService(new FixedRandom(10))
            .Roll(
                character,
                0,
                element: DamageElement.Cold);

        Assert.Equal(15, result.AdjustedRoll);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(4, false)]
    public void ImmuneParalysisPoisonSetsSaveTypeZeroRollToOneHundred(
        int saveType,
        bool shouldSucceed)
    {
        // effhndlr.pas:1945-1950: only saveType 0 becomes 100.
        var character = CreateCharacter();
        character.SavingThrows.Set(saveType, saveType == 0 ? (byte)100 : byte.MaxValue);
        character.AddEffect(new(KnownEffectIds.ImmuneParalysisPoison, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.ImmuneParalysisPoison, 0, 1, 0));

        var result = new SavingThrowService(new FixedRandom(2)).Roll(character, saveType);

        Assert.Equal(shouldSucceed, result.Saved);
        Assert.Equal(shouldSucceed ? 100 : 2, result.AdjustedRoll);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void ImmuneParalysisPoisonDoesNotAffectNaturalRolls(
        int roll,
        bool shouldSucceed)
    {
        // fxengine.pas:593-596: natural 1/20 skip condition 12.
        var character = CreateCharacter();
        character.SavingThrows.Set(0, byte.MaxValue);
        character.AddEffect(new(KnownEffectIds.ImmuneParalysisPoison, 0, 1, 0));

        var result = new SavingThrowService(new FixedRandom(roll)).Roll(character, 0);

        Assert.Equal(shouldSucceed, result.Saved);
        Assert.Equal(roll, result.AdjustedRoll);
    }

    [Fact]
    public void PrayerSidePenaltyAndBonusWrapInSavingThrow()
    {
        // fxengine.pas:607-610 and effhndlr.pas:1296-1305.
        var character = CreateCharacter();
        character.SavingThrows.Set(0, 10);
        character.Runtime.Hostile = 1;
        character.AddEffect(new(KnownEffectIds.Prayer, 0, 16, 0));

        var result = new SavingThrowService(new FixedRandom(10)).Roll(character, 0);

        Assert.True(result.Saved);
        Assert.Equal(11, result.AdjustedRoll);

        character.Runtime.Hostile = 0;
        result = new SavingThrowService(new FixedRandom(10)).Roll(character, 0);
        Assert.False(result.Saved);
        Assert.Equal(9, result.AdjustedRoll);
    }

    [Fact]
    public void AppliesSaveBonusModifierAndThreshold()
    {
        var character = CreateCharacter();
        character.SavingThrows.Bonus = 2;
        character.SavingThrows.Set(2, 12);

        var result = new SavingThrowService(new FixedRandom(8))
            .Roll(character, 2, 2);

        Assert.True(result.Saved);
        Assert.Equal(12, result.AdjustedRoll);
    }

    [Fact]
    public void DuplicateBlindnessPenalizesSavingThrowOnce()
    {
        // fxengine.pas:607-610,432-437 and effhndlr.pas:1056-1062: 10 - 4 = 6.
        var character = CreateCharacter();
        character.SavingThrows.Set(0, 5);
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = new SavingThrowService(new FixedRandom(10)).Roll(character, 0);

        Assert.True(result.Saved);
        Assert.Equal(6, result.AdjustedRoll);
    }

    [Fact]
    public void NonNaturalRollsWrapEverySignedBonusAndModifierToAByte()
    {
        // fxengine.pas:594-610, gdvars.pas:392 and types.pas:352.
        var character = CreateCharacter();
        character.SavingThrows.Set(0, 128);

        for (var roll = 2; roll < 20; roll++)
        {
            var service = new SavingThrowService(new FixedRandom(roll));
            for (var bonus = (int)sbyte.MinValue; bonus <= sbyte.MaxValue; bonus++)
            {
                character.SavingThrows.Bonus = (sbyte)bonus;
                for (var modifier = (int)sbyte.MinValue; modifier <= sbyte.MaxValue; modifier++)
                {
                    var expected = (roll + bonus + modifier + 512) % 256;
                    var result = service.Roll(character, 0, (sbyte)modifier);

                    Assert.Equal(expected, result.AdjustedRoll);
                    Assert.Equal(expected >= 128, result.Saved);
                }
            }
        }
    }

    [Theory]
    [InlineData(2, 0, 254, true)]
    [InlineData(4, 0, 0, false)]
    [InlineData(19, -20, 251, true)]
    public void BlindnessPenaltyUsesByteWrap(
        int roll, sbyte modifier, int expected, bool saved)
    {
        // fxengine.pas:607-610, gdvars.pas:392, effhndlr.pas:1056-1062.
        var character = CreateCharacter();
        character.SavingThrows.Set(0, 10);
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = new SavingThrowService(new FixedRandom(roll))
            .Roll(character, 0, modifier);

        Assert.Equal(expected, result.AdjustedRoll);
        Assert.Equal(saved, result.Saved);
    }

    [Fact]
    public void ExtremePoisonResistanceModifierUsesByteWrapping()
    {
        // effhndlr.pas:1412-1429 adds a byte strength into the save modifier.
        // The modern API accepts the full domain without sbyte overflow.
        var character = CreateCharacter();
        character.SavingThrows.Set(0, 20);

        var result = new SavingThrowService(new FixedRandom(10))
            .Roll(character, 0, 4 + 255);

        Assert.Equal(13, result.AdjustedRoll);
        Assert.False(result.Saved);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void NaturalRollsBypassEvenExtremeModifiers(int roll, bool saved)
    {
        // fxengine.pas:594-598 returns before bonus and effect adjustments.
        var character = CreateCharacter();
        character.SavingThrows.Bonus = sbyte.MinValue;
        character.SavingThrows.Set(0, byte.MaxValue);
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = new SavingThrowService(new FixedRandom(roll))
            .Roll(character, 0, sbyte.MinValue);

        Assert.Equal(saved, result.Saved);
        Assert.Equal(roll, result.AdjustedRoll);
    }

    private static Character CreateCharacter(sbyte alignment = 0) =>
        new(
            new CharacterIdentity(new(1), "Saver", Race.Human, CharacterClass.Fighter, 0, alignment),
            new(),
            new());

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
