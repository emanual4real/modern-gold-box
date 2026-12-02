using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampSessionTests
{
    [Fact]
    public void OwnsDeterministicGameClock()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        session.Clock.Advance(GameClockUnit.Minute, 5);

        Assert.Equal(5, session.Clock[GameClockUnit.Minute]);
    }

    [Fact]
    public void RestoreAfterEnterPreservesLoadedSpellPreparation()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(3), pending: true);
        character.Spells.SetPreparationElapsedMinutes(120);
        var session = new CampSession(new Party([character]));

        session.Enter();
        session.RestoreModernState(
            session.Clock.Snapshot(),
            0,
            0,
            new Dictionary<int, int> { [1] = 120 });

        Assert.Null(character.Spells.Memorized[0]);
        Assert.Equal(120, character.Spells.SpellPreparationElapsedMinutes);
    }

    [Fact]
    public void AdvancesTimedEffectsAndClockTogether()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 10, 1, 0));
        character.AddEffect(new(new(8), 0, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Single(character.Effects);
        Assert.Equal(new EffectId(8), character.Effects[0].Id);
        Assert.Single(advance.ExpiredEffects);
        Assert.Equal(new EffectId(5), advance.ExpiredEffects[0].Id);
        Assert.Equal(0, session.Clock[GameClockUnit.Minute]);
        Assert.Equal(1, session.Clock[GameClockUnit.TenMinutes]);
    }

    [Fact]
    public void LeavesTimedEffectWithRemainingDuration()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(5), 15, 1, 0));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(10);

        Assert.Equal(5, character.Effects[0].Duration);
    }

    [Fact]
    public void ReportsOnRemoveRequirementForExpiredEffect()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(55), 5, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(5);

        var expired = Assert.Single(advance.ExpiredEffects);
        Assert.Equal(1, expired.OnRemove);
        Assert.False(expired.HandlerApplied);
    }

    [Fact]
    public void SlowPoisonExpiryKillsPoisonedCharacterAndClearsPoisonEffects()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 1, 0));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Equal(CreatureStatus.Dead, character.Status);
        Assert.Equal(0, character.CurrentHitPoints);
        Assert.False(character.InPlay);
        Assert.Empty(character.Effects);
        Assert.True(Assert.Single(advance.ExpiredEffects).HandlerApplied);
    }

    [Fact]
    public void SlowPoisonExpiryDoesNothingLethalWithoutPoisonedEffect()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 0, 1, 0));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(10);

        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void PoisonDamageTicksEveryTenMinutesAndRenews()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 7, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(25);

        Assert.Equal(8, character.CurrentHitPoints);
        var renewed = Assert.Single(character.Effects);
        Assert.Equal(KnownEffectIds.PoisonDamage, renewed.Id);
        Assert.Equal(7, renewed.Strength);
        Assert.Equal(5, renewed.Duration);
        Assert.Equal(2, advance.ExpiredEffects.Count);
        Assert.All(advance.ExpiredEffects, effect =>
        {
            Assert.True(effect.HandlerApplied);
            Assert.Equal(1, effect.DamageApplied);
        });
    }

    [Fact]
    public void PoisonDamageDoesNotReduceOneHitPoint()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 1;
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Equal(1, character.CurrentHitPoints);
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void SlowPoisonExpirySuppressesPoisonDamageRenewal()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 10;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 1, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(10);

        Assert.Empty(character.Effects);
    }

    [Fact]
    public void DiseaseStrengthRenewalReducesStrengthEveryHour()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(10, 10);
        character.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 7, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(60);

        Assert.Equal(9, character.Abilities[Ability.Strength].Current);
        var renewed = Assert.Single(character.Effects);
        Assert.Equal(KnownEffectIds.DiseaseStrength, renewed.Id);
        Assert.Equal(60, renewed.Duration);
        Assert.True(Assert.Single(advance.ExpiredEffects).HandlerApplied);
    }

    [Fact]
    public void DiseaseStrengthAtFloorMakesCharacterHelpless()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(3, 3);
        character.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, 1, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(60);

        Assert.True(character.HasEffect(KnownEffectIds.Helpless));
    }

    [Fact]
    public void DiseaseHitPointRenewalDamagesAndRenews()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(10);

        Assert.Equal(4, character.CurrentHitPoints);
        Assert.Equal(10, Assert.Single(character.Effects).Duration);
        Assert.Equal(1, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void DiseaseActivationStartsBothPeriodicEffects()
    {
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.Abilities[Ability.Strength] = new(10, 10);
        character.AddEffect(new(KnownEffectIds.Diseased, 1, 4, 1));
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1);

        Assert.True(character.HasEffect(KnownEffectIds.DiseaseStrength));
        Assert.True(character.HasEffect(KnownEffectIds.DiseaseHitPoints));
        Assert.Equal(9, character.Abilities[Ability.Strength].Current);
        Assert.Equal(4, character.CurrentHitPoints);
        Assert.Equal(1, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void DiseaseHitPointHandlerDoesNotDamageOutOfPlayCharacter()
    {
        // effhndlr.pas:1257-1269 calls InflictNonWeaponDamage;
        // fxengine.pas:985-988 only inflicts damage when in play.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.InPlay = false;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
        Assert.Equal(10, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void DiseaseDamageIsCancelledButItsTimerIsRenewed()
    {
        // fxengine.pas:978-988,396-403; effhndlr.pas:1350-1354.
        var character = CreateCharacter();
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 7, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
        var renewed = Assert.Single(character.Effects, effect => effect.Id == KnownEffectIds.DiseaseHitPoints);
        Assert.Equal(10, renewed.Duration);
        Assert.Equal(7, renewed.Strength);
    }

    [Fact]
    public void DiseaseAtOneHitPointStillAddsHelplessWhenDamageIsCancelled()
    {
        // effhndlr.pas:1259-1269 adds helpless without attempting damage at HP <= 1.
        var character = CreateCharacter();
        character.CurrentHitPoints = 1;
        character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 7, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(1, character.CurrentHitPoints);
        Assert.True(character.HasEffect(KnownEffectIds.Helpless));
        Assert.Equal(0, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void DiseaseDamagesAnimatedCharacterWithoutChangingStatus()
    {
        // charhlp.pas:1316-1342 keeps an animated creature in play above zero HP.
        var character = CreateCharacter();
        character.Status = CreatureStatus.Animated;
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));

        new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(CreatureStatus.Animated, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(4, character.CurrentHitPoints);
    }

    [Theory]
    [InlineData(CreatureStatus.Unconscious)]
    [InlineData(CreatureStatus.Dead)]
    public void DiseaseDamagePutsInconsistentNonActiveStatusesOutOfPlay(CreatureStatus status)
    {
        // charhlp.pas:1310-1342 sets HP to zero and clears inPlay unless status is Okay or Animated.
        var character = CreateCharacter();
        character.Status = status;
        character.CurrentHitPoints = 5;
        character.InPlay = true;
        character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 2, 1));

        var advance = new CampSession(new Party([character])).AdvanceTime(10);

        Assert.Equal(status, character.Status);
        Assert.False(character.InPlay);
        Assert.Equal(0, character.CurrentHitPoints);
        Assert.Equal(1, Assert.Single(advance.ExpiredEffects).DamageApplied);
    }

    [Fact]
    public void RegenerationRenewsAndRestoresEligibleCharacter()
    {
        var character = CreateCharacter();
        character.Status = CreatureStatus.Unconscious;
        character.InPlay = false;
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 9;
        character.AddEffect(new(KnownEffectIds.Regeneration, 60, 255, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(60);

        Assert.Equal(10, character.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, character.Status);
        Assert.True(character.InPlay);
        Assert.Equal(60, Assert.Single(character.Effects).Duration);
    }

    [Fact]
    public void InvisibilityRenewalAddsOneMinuteInvisibleEffect()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.RenewInvisibility, 1, 1, 1));
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(1);

        var renewed = Assert.Single(character.Effects);
        Assert.Equal(KnownEffectIds.Invisibility, renewed.Id);
        Assert.Equal(1, renewed.Duration);
        Assert.Equal(12, renewed.Strength);
        Assert.Equal(0, renewed.OnRemove);
    }

    [Fact]
    public void RestoresOneHitPointAfterTwentyFourHours()
    {
        var character = CreateCharacter();
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 5;
        var session = new CampSession(new Party([character]));

        var advance = session.AdvanceTime(1_440);

        Assert.Equal(6, character.CurrentHitPoints);
        var healing = Assert.Single(advance.NaturalHealing);
        Assert.Equal(1, healing.HitPointsRestored);
    }

    [Fact]
    public void NaturalHealingCarriesAcrossInterruptedRests()
    {
        var character = CreateCharacter();
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 5;
        var session = new CampSession(new Party([character]));

        session.AdvanceTime(1_000);
        var advance = session.AdvanceTime(440);

        Assert.Equal(6, character.CurrentHitPoints);
        Assert.Single(advance.NaturalHealing);
    }

    [Fact]
    public void NaturalHealingDoesNotReviveDisabledOrHealthyCharacter()
    {
        var disabled = CreateCharacter();
        disabled.MaximumHitPoints = 10;
        disabled.CurrentHitPoints = 5;
        disabled.Status = CreatureStatus.Unconscious;
        var healthy = new Character(
            new CharacterIdentity(new(2), "Healthy", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new())
        {
            MaximumHitPoints = 10,
            CurrentHitPoints = 10,
        };
        var session = new CampSession(new Party([disabled, healthy]));

        var advance = session.AdvanceTime(1_440);

        Assert.Empty(advance.NaturalHealing);
        Assert.Equal(5, disabled.CurrentHitPoints);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
