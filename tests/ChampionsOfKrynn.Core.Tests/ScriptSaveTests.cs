using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ScriptSaveTests
{
    [Fact]
    public void NaturalOneAlwaysFails()
    {
        var result = Rules(1)
            .Save(CreateCharacter(), CreateCharacter(), 0, 0);

        Assert.False(result.Saved);
    }

    [Fact]
    public void NaturalTwentyAlwaysSucceeds()
    {
        var result = Rules(20)
            .Save(CreateCharacter(), CreateCharacter(), 0, 0);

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

        var result = Rules(10)
            .Save(target, attacker, 0, 0);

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

        var result = Rules(10).Save(character, character, 0, 0);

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

        Rules(10).Save(character, character, 0, 0);

        Assert.Equal(3, character.Runtime.FrontArmorClass);
    }

    [Fact]
    public void ShieldKeepsBetterArmorClassWhenSaving()
    {
        var character = CreateCharacter();
        character.Runtime.FrontArmorClass = 1;
        character.AddEffect(new(KnownEffectIds.Shield, 0, 1, 0));

        Rules(10).Save(character, character, 0, 0);

        Assert.Equal(1, character.Runtime.FrontArmorClass);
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

        var result = Rules(2).Save(character, character, (byte)saveType, 0);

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

        var result = Rules(roll).Save(character, character, 0, 0);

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

        var result = Rules(10).Save(character, character, 0, 0);

        Assert.True(result.Saved);
        Assert.Equal(11, result.AdjustedRoll);

        character.Runtime.Hostile = 0;
        result = Rules(10).Save(character, character, 0, 0);
        Assert.False(result.Saved);
        Assert.Equal(9, result.AdjustedRoll);
    }

    [Fact]
    public void AppliesSaveBonusModifierAndThreshold()
    {
        var character = CreateCharacter();
        character.SavingThrows.Bonus = 2;
        character.SavingThrows.Set(2, 12);

        var result = Rules(8)
            .Save(character, character, 2, 2);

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

        var result = Rules(10).Save(character, character, 0, 0);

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
            var service = Rules(roll);
            for (var bonus = (int)sbyte.MinValue; bonus <= sbyte.MaxValue; bonus++)
            {
                character.SavingThrows.Bonus = (sbyte)bonus;
                for (var modifier = (int)sbyte.MinValue; modifier <= sbyte.MaxValue; modifier++)
                {
                    var expected = (roll + bonus + modifier + 512) % 256;
                    var result = service.Save(character, character, 0, unchecked((byte)modifier));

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

        var result = Rules(roll)
            .Save(character, character, 0, unchecked((byte)modifier));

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

        var result = Rules(10)
            .Save(character, character, 0, unchecked((byte)(4 + 255)));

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

        var result = Rules(roll)
            .Save(character, character, 0, unchecked((byte)sbyte.MinValue));

        Assert.Equal(saved, result.Saved);
        Assert.Equal(roll, result.AdjustedRoll);
    }

    // effhndlr.pas:1907-1920: on save types 0, 2 and 4 a Constitution of 14 to 17 adds 4.
    [Theory]
    [InlineData(0, 14)]
    [InlineData(1, 10)]
    [InlineData(4, 14)]
    public void ConstitutionSaveBonusAppliesToItsSaveTypes(int saveType, int expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Constitution] = new(16, 16);
        character.AddEffect(new(new(EffectKind.ConstitutionSaveBonus), 0, 1, 0));

        var result = Rules(10).Save(character, character, (byte)saveType, 0);

        Assert.Equal(expected, result.AdjustedRoll);
    }

    private static ScriptDamageRules Rules(int roll) => new(new Party([CreateCharacter()]), new FixedRandom(roll));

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
