using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Temple;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class TempleServiceTests
{
    [Theory]
    [InlineData(TempleServiceKind.CureBlindness, 500)]
    [InlineData(TempleServiceKind.CureDisease, 500)]
    [InlineData(TempleServiceKind.CureLightWounds, 50)]
    [InlineData(TempleServiceKind.CureSeriousWounds, 175)]
    [InlineData(TempleServiceKind.CureCriticalWounds, 300)]
    [InlineData(TempleServiceKind.Heal, 2500)]
    [InlineData(TempleServiceKind.NeutralizePoison, 500)]
    [InlineData(TempleServiceKind.RaiseDead, 2750)]
    [InlineData(TempleServiceKind.RemoveCurse, 1750)]
    [InlineData(TempleServiceKind.StoneToFlesh, 1000)]
    public void ReportsSourceServicePrices(
        TempleServiceKind service,
        long cost)
    {
        var result = new TempleService(new FixedRandom(1)).Execute(
            CreateCharacter(),
            service,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: true);

        Assert.Equal(cost, result.CostInSteel);
        Assert.Equal(TempleServiceOutcome.InsufficientFunds, result.Outcome);
    }

    [Fact]
    public void UsesCharacterFundsBeforePoolFunds()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(700);
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        var pool = MoneyRules.CoinsInSteel(1_000);

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.CureBlindness,
            pool,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(TempleServiceOutcome.Applied, result.Outcome);
        Assert.False(result.PaidFromPool);
        Assert.Equal(200, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(1_000, MoneyRules.CoinValueInSteel(result.Pool));
        Assert.False(character.HasEffect(KnownEffectIds.Blind));
    }

    [Fact]
    public void UsesPoolOnlyWhenCharacterCannotCoverFullPrice()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(499);

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.CureBlindness,
            MoneyRules.CoinsInSteel(500),
            acceptPayment: true,
            acceptCureWithoutCondition: true);

        Assert.Equal(TempleServiceOutcome.NoEffect, result.Outcome);
        Assert.True(result.PaidFromPool);
        Assert.Equal(499, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(0, MoneyRules.CoinValueInSteel(result.Pool));
    }

    [Fact]
    public void DoesNotCombineCharacterAndPoolFunds()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(499);
        var pool = MoneyRules.CoinsInSteel(1);

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.CureBlindness,
            pool,
            acceptPayment: true,
            acceptCureWithoutCondition: true);

        Assert.Equal(TempleServiceOutcome.InsufficientFunds, result.Outcome);
        Assert.Equal(499, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(1, MoneyRules.CoinValueInSteel(result.Pool));
    }

    [Fact]
    public void ConfirmsUnneededCureBeforePayment()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(500);
        var service = new TempleService(new FixedRandom(1));

        var confirmation = service.Execute(
            character,
            TempleServiceKind.CureBlindness,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);
        var decline = service.Execute(
            character,
            TempleServiceKind.CureBlindness,
            Money.Empty,
            acceptPayment: false,
            acceptCureWithoutCondition: true);
        var accepted = service.Execute(
            character,
            TempleServiceKind.CureBlindness,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: true);

        Assert.Equal(
            TempleServiceOutcome.ConfirmationRequired,
            confirmation.Outcome);
        Assert.Equal(
            TempleServiceOutcome.PaymentDeclined,
            decline.Outcome);
        Assert.Equal(TempleServiceOutcome.NoEffect, accepted.Outcome);
        Assert.Equal(0, MoneyRules.CoinValueInSteel(character.Money));
    }

    [Fact]
    public void CureDiseaseRemovesEachSourceDiseaseEffectAndReportsMissingRecalculation()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(500);
        foreach (var id in new byte[] { 31, 34, 43, 44, 50, 57 })
        {
            character.AddEffect(new(new(id), 10, 1, 0));
        }

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.CureDisease,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(
            TempleServiceOutcome.PartiallyApplied,
            result.Outcome);
        Assert.Empty(character.Effects);
        Assert.Equal(0, MoneyRules.CoinValueInSteel(character.Money));
    }

    [Fact]
    public void HealUsesOneD4RemainderAndRemovesBlindnessAndFeeblemind()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(2_500);
        character.CurrentHitPoints = 6;
        character.MaximumHitPoints = 10;
        foreach (var id in new byte[] { 33, 31, 34, 43, 44, 50, 57, 68 })
        {
            character.AddEffect(new(new(id), 10, 1, 0));
        }

        var result = new TempleService(new FixedRandom(2)).Execute(
            character,
            TempleServiceKind.Heal,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(
            TempleServiceOutcome.PartiallyApplied,
            result.Outcome);
        Assert.Equal(2, result.HealingAmount);
        Assert.Equal(8, character.CurrentHitPoints);
        Assert.DoesNotContain(
            character.Effects,
            effect => effect.Id == KnownEffectIds.Blind);
        Assert.DoesNotContain(
            character.Effects,
            effect => effect.Id == KnownEffectIds.Feebleminded);
        Assert.Equal(0, MoneyRules.CoinValueInSteel(character.Money));
    }

    [Fact]
    public void WoundHealingPreservesPascalByteOverflow()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(50);
        character.CurrentHitPoints = 250;
        character.MaximumHitPoints = byte.MaxValue;

        var result = new TempleService(new FixedRandom(8)).Execute(
            character,
            TempleServiceKind.CureLightWounds,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(8, result.HealingAmount);
        Assert.Equal(2, character.CurrentHitPoints);
    }

    [Theory]
    [InlineData(TempleServiceKind.CureLightWounds, 50, 4)]
    [InlineData(TempleServiceKind.CureSeriousWounds, 175, 9)]
    [InlineData(TempleServiceKind.CureCriticalWounds, 300, 15)]
    public void WoundServicesRollSourceDiceAndBonuses(
        TempleServiceKind service,
        long cost,
        int expectedHealing)
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(cost);
        character.MaximumHitPoints = 30;

        var result = new TempleService(new FixedRandom(4)).Execute(
            character,
            service,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(TempleServiceOutcome.Applied, result.Outcome);
        Assert.Equal(expectedHealing, result.HealingAmount);
        Assert.Equal(expectedHealing, character.CurrentHitPoints);
    }

    [Fact]
    public void RaiseDeadRestoresEligibleCharacterAndAppliesConstitutionBasedHitPointLoss()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(2_750);
        character.Status = CreatureStatus.Dead;
        character.InPlay = false;
        character.CurrentHitPoints = 0;
        character.MaximumHitPoints = 20;
        character.Progression.RolledHitPoints = 10;
        character.Progression.SetClassLevel((int)CharacterClass.Fighter, 2);
        character.Abilities[Ability.Constitution] = new(16, 16);
        character.AddEffect(new(KnownEffectIds.Animated, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.RaiseDead,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(TempleServiceOutcome.Applied, result.Outcome);
        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(1, character.CurrentHitPoints);
        Assert.Equal(15, character.MaximumHitPoints);
        Assert.Equal(15, character.Abilities[Ability.Constitution].Current);
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void RaiseDeadChargesAfterConfirmationButDoesNotRaiseRestrictedElf()
    {
        var character = CreateCharacter(Race.SilvanestiElf);
        character.Money = MoneyRules.CoinsInSteel(2_750);
        character.Status = CreatureStatus.Dead;

        var service = new TempleService(new FixedRandom(1));
        var confirmation = service.Execute(
            character,
            TempleServiceKind.RaiseDead,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);
        var accepted = service.Execute(
            character,
            TempleServiceKind.RaiseDead,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: true);

        Assert.Equal(
            TempleServiceOutcome.ConfirmationRequired,
            confirmation.Outcome);
        Assert.Equal(TempleServiceOutcome.NoEffect, accepted.Outcome);
        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.Equal(0, MoneyRules.CoinValueInSteel(character.Money));
    }

    [Fact]
    public void NeutralizePoisonRestoresCharacterAndRemovesPoisonEffects()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(500);
        character.Status = CreatureStatus.Dead;
        character.InPlay = false;
        character.CurrentHitPoints = 0;
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 0));

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.NeutralizePoison,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(TempleServiceOutcome.Applied, result.Outcome);
        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(1, character.CurrentHitPoints);
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void RemoveCursePrefersCurseEffectToCursedItems()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(1_750);
        var item = CreateCursedItem();
        character.AddItem(item);
        character.AddEffect(new(KnownEffectIds.Cursed, 0, 1, 0));

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.RemoveCurse,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(TempleServiceOutcome.Applied, result.Outcome);
        Assert.False(character.HasEffect(KnownEffectIds.Cursed));
        Assert.True(item.Equipped);
    }

    [Fact]
    public void RemoveCurseUnequipsCursedItemAndReportsMissingItemHandler()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(1_750);
        var item = CreateCursedItem();
        character.AddItem(item);

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.RemoveCurse,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(
            TempleServiceOutcome.PartiallyApplied,
            result.Outcome);
        Assert.False(item.Equipped);
    }

    [Fact]
    public void StoneToFleshRestoresStonedCharacterAtOneHitPoint()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(1_000);
        character.Status = CreatureStatus.Stoned;
        character.InPlay = false;
        character.CurrentHitPoints = 0;

        var result = new TempleService(new FixedRandom(1)).Execute(
            character,
            TempleServiceKind.StoneToFlesh,
            Money.Empty,
            acceptPayment: true,
            acceptCureWithoutCondition: false);

        Assert.Equal(TempleServiceOutcome.Applied, result.Outcome);
        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(1, character.CurrentHitPoints);
    }

    private static Character CreateCharacter(
        Race race = Race.Human) =>
        new(
            new CharacterIdentity(
                new(1),
                "Temple test",
                race,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new());

    private static Item CreateCursedItem() =>
        new(
            new(1),
            "Cursed test item",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Cursed = true,
            Equipped = true,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
