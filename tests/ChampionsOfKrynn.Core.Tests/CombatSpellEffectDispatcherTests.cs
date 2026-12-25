using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSpellEffectDispatcherTests
{
    [Fact]
    public void GroundCastDispatchesEachAreaTargetOnce()
    {
        // cbtacts.pas:1202-1211 builds the source target list around a
        // ground-selected area cell, then resolves every collected target.
        var profile = new CombatSpellProfile(
            new(SpellKind.Fireball),
            CastTime: 3,
            Range: 20,
            EffectKind: CombatSpellEffectKind.Damage,
            DiceCount: 2,
            DiceSides: 6,
            Element: DamageElement.Fire);
        var caster = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            5);
        var first = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy);
        var second = CreateCombatant(
            3,
            new(3, 1),
            CombatSide.Enemy);
        var session = new CombatSession(
            [caster, first, second],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        var cast = new CombatSpellCastOutcome(
            profile.Spell,
            caster.Character.Identity.Id,
            first.Character.Identity.Id,
            false,
            true,
            TargetPosition: first.Position,
            AreaTargets:
            [
                first.Character.Identity.Id,
                second.Character.Identity.Id,
            ]);

        var result =
            new CombatSpellEffectDispatcher(
                new([profile]),
                new SequenceRandom(2, 4))
                .Dispatch(session, cast);

        Assert.Equal(12, result.AmountApplied);
        Assert.Equal(
            14,
            first.Character.CurrentHitPoints);
        Assert.Equal(
            14,
            second.Character.CurrentHitPoints);
    }

    [Theory]
    [InlineData(15, 3, 3, 8, 8)]
    [InlineData(20, 3, 20, 11, 11)]
    [InlineData(65, 1, 3, 8, 8)]
    [InlineData(87, 1, 2, 6, 6)]
    public void SourceDirectDamageProfilesUsePascalFormulas(
        byte spellId,
        sbyte casterLevel,
        int roll,
        int expectedRolled,
        int expectedApplied)
    {
        var (session, outcome) =
            CreateSourceCast(spellId, casterLevel);

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(roll))
            .Dispatch(session, outcome);

        Assert.Equal(expectedRolled, result.AmountRolled);
        Assert.Equal(expectedApplied, result.AmountApplied);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 5)]
    [InlineData(4, 10)]
    [InlineData(5, 15)]
    public void MagicMissileRollsCasterLevelPlusOneHalvedMissiles(
        sbyte casterLevel,
        int expected)
    {
        // magic.pas:1305-1310: cl := GetCasterLevel + 1, then
        // cl div 2 + RollDamageDice(cl div 2, 4) as one damage value.
        // Every d4 rolls 4: level 1 and 2 give one missile (4 + 1),
        // level 4 two (8 + 2), level 5 three (12 + 3).
        var (session, outcome) = CreateSourceCast(15, casterLevel);

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(4))
            .Dispatch(session, outcome);

        Assert.Equal(expected, result.AmountRolled);
        Assert.Equal(expected, result.AmountApplied);
        Assert.Equal(
            20 - expected,
            session.GetCombatant(outcome.Target)
                .Character.CurrentHitPoints);
    }

    [Fact]
    public void MagicMissileIgnoresTheFireResistanceRing()
    {
        // magic.pas:1309 passes element 8 to ResolveSpell; EffRingFireRes
        // (effhndlr.pas:1383-1393) acts only on element bit $01, so the
        // missile count it would read from diceCount never applies.
        var (session, outcome) = CreateSourceCast(15, 5);
        session.GetCombatant(outcome.Target).Character.AddEffect(
            new(KnownEffectIds.RingFireRes, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(4))
            .Dispatch(session, outcome);

        Assert.Equal(15, result.AmountApplied);
    }

    [Fact]
    public void DamageSpellHalvesDamageOnSuccessfulSave()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.MagicMissile),
            0,
            6,
            EffectKind: CombatSpellEffectKind.Damage,
            DiceCount: 1,
            DiceSides: 8,
            SaveType: 0);
        var (session, outcome) = CreateCast(profile);
        session.GetCombatant(outcome.Target).Character.SavingThrows.Set(0, 10);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(12))
            .Dispatch(session, outcome);

        Assert.Equal(8, result.AmountRolled);
        Assert.Equal(4, result.AmountApplied);
        Assert.True(result.SavingThrow!.Saved);
    }

    [Fact]
    public void DuplicateFireResistanceAddsSaveBonusOnce()
    {
        // fxengine.pas:607-610,432-437 and effhndlr.pas:908-913: 8 + 3 = 11.
        var profile = new CombatSpellProfile(
            new(SpellKind.MagicMissile),
            0,
            6,
            Element: DamageElement.Fire,
            SaveType: 0);
        var (session, outcome) = CreateCast(profile);
        var character = session.GetCombatant(outcome.Target).Character;
        character.SavingThrows.Set(0, 12);
        character.AddEffect(new(new(EffectKind.ResistFire), 0, 1, 0));
        character.AddEffect(new(new(EffectKind.ResistFire), 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(new([profile]), new FixedRandom(8))
            .Dispatch(session, outcome);

        Assert.False(result.SavingThrow!.Saved);
        Assert.Equal(11, result.SavingThrow.AdjustedRoll);
    }

    [Theory]
    [InlineData(50, DamageElement.Cold)]
    [InlineData(54, DamageElement.Fire)]
    public void VulnerabilityImprovesSaveAgainstOppositeElement(byte id, DamageElement element)
    {
        // magic.pas:849-856; fxengine.pas:607-610; effhndlr.pas:1308-1321: 10 + 2 = 12.
        var profile = new CombatSpellProfile(
            new(SpellKind.MagicMissile),
            0,
            6,
            EffectKind: CombatSpellEffectKind.Damage,
            DiceCount: 1,
            DiceSides: 6,
            SaveType: 0,
            Element: element);
        var (session, outcome) = CreateCast(profile);
        var character = session.GetCombatant(outcome.Target).Character;
        character.SavingThrows.Set(0, 12);
        character.AddEffect(new(EffectId.FromChampions(id), 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(new([profile]), new FixedRandom(10))
            .Dispatch(session, outcome);

        Assert.True(result.SavingThrow!.Saved);
        Assert.Equal(12, result.SavingThrow.AdjustedRoll);
        Assert.Equal(3, result.AmountApplied);
    }

    [Fact]
    public void WrappedSavingThrowCanNegateASpell()
    {
        // fxengine.pas:594-610 and effhndlr.pas:1056-1062: byte(2 - 4) = 254.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Helpless,
            SaveType: 0,
            SaveNegates: true);
        var (session, outcome) = CreateCast(profile);
        var character = session.GetCombatant(outcome.Target).Character;
        character.SavingThrows.Set(0, 12);
        character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(new([profile]), new FixedRandom(2))
            .Dispatch(session, outcome);

        Assert.True(result.SavingThrow!.Saved);
        Assert.Equal(254, result.SavingThrow.AdjustedRoll);
        Assert.Null(result.EffectApplied);
        Assert.False(character.HasEffect(KnownEffectIds.Helpless));
    }

    [Theory]
    [InlineData(96, 11)]
    [InlineData(96, 53)]
    [InlineData(97, 52)]
    [InlineData(99, 52)]
    [InlineData(99, 55)]
    public void ImmunityEffectsNullifyMatchingSpellEffects(byte immunityId, byte effectId)
    {
        // effhndlr.pas:1930-1938 nullifies sleep/charm and paralysis IDs.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: EffectId.FromChampions(effectId),
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(EffectId.FromChampions(immunityId), 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Null(result.EffectApplied);
        Assert.False(target.Character.HasEffect(EffectId.FromChampions(effectId)));
    }

    [Theory]
    [InlineData(11)]
    [InlineData(31)]
    [InlineData(53)]
    public void ParalysisImmunityDoesNotNullifySleepCharmOrHelpless(byte effectId)
    {
        // effhndlr.pas:1936-1938 nullifies only effect 52.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: EffectId.FromChampions(effectId),
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(KnownEffectIds.ImmuneParalysis, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(EffectId.FromChampions(effectId), result.EffectApplied);
        Assert.True(target.Character.HasEffect(EffectId.FromChampions(effectId)));
    }

    [Theory]
    [InlineData(52)]
    [InlineData(55)]
    public void ParalysisPoisonImmunityNullifiesBothBoundedEffects(byte effectId)
    {
        // effhndlr.pas:1945-1950 nullifies effect 55 and 52.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: EffectId.FromChampions(effectId),
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(
            KnownEffectIds.ImmuneParalysisPoison,
            0,
            1,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.ImmuneParalysisPoison,
            0,
            2,
            1));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Null(result.EffectApplied);
        Assert.False(target.Character.HasEffect(EffectId.FromChampions(effectId)));
    }

    [Theory]
    [InlineData(11)]
    [InlineData(53)]
    public void SleepCharmImmunityNullifiesCharmAndHelplessFiftyThree(
        byte effectId)
    {
        // effhndlr.pas:1930-1934 nullifies effect IDs 11 and 53.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: EffectId.FromChampions(effectId),
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(
            KnownEffectIds.ImmuneSleepCharm,
            0,
            1,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.ImmuneSleepCharm,
            0,
            2,
            1));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Null(result.EffectApplied);
        Assert.False(target.Character.HasEffect(EffectId.FromChampions(effectId)));
    }

    [Fact]
    public void SleepCharmImmunityDoesNotStopEffectThirtyOne()
    {
        // effhndlr.pas:1930-1934: NullifyAttack(11) and (53) only.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Helpless,
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(
            new(KnownEffectIds.ImmuneSleepCharm, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Helpless, result.EffectApplied);
    }

    [Fact]
    public void HalfElfResistanceCanNullifyHelplessEffectAtThirtyPercent()
    {
        // effhndlr.pas:900-904: d100 <=30 nullifies 11/53.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.HelplessFiftyThree,
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile, targetRace: Race.HalfElf);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(KnownEffectIds.HalfElfResistance, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(30))
            .Dispatch(session, outcome);

        Assert.Null(result.EffectApplied);
        Assert.False(target.Character.HasEffect(
            KnownEffectIds.HelplessFiftyThree));
    }

    [Theory]
    [InlineData(Race.SilvanestiElf, 11)]
    [InlineData(Race.SilvanestiElf, 53)]
    [InlineData(Race.QualinestiElf, 11)]
    [InlineData(Race.QualinestiElf, 53)]
    [InlineData(Race.HalfElf, 11)]
    [InlineData(Race.HalfElf, 53)]
    public void ElfResistanceCoversTheFullD100Domain(Race race, byte effectValue)
    {
        // effhndlr.pas:1922-1927: d100 <=90 nullifies matching Charm/Helpless effects.
        for (var roll = 1; roll <= 100; roll++)
        {
            var profile = new CombatSpellProfile(
                new(SpellKind.ProtectionFromGoodRadius),
                0,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: EffectId.FromChampions(effectValue),
                EffectDuration: 100);
            var (session, outcome) = CreateCast(profile, targetRace: race);
            var target = session.GetCombatant(outcome.Target);
            target.Character.AddEffect(new(KnownEffectIds.ElfResistance, 0, 1, 0));

            var result = new CombatSpellEffectDispatcher(
                new([profile]),
                new FixedRandom(roll))
                .Dispatch(session, outcome);

            Assert.Equal(
                roll <= 90 ? null : EffectId.FromChampions(effectValue),
                result.EffectApplied);
        }
    }

    [Theory]
    [InlineData(11)]
    [InlineData(53)]
    public void ElfResistanceTestsNoRaceOfItsHolder(byte effectValue)
    {
        // effhndlr.pas:1922-1928 reads no race; chargen.pas:346 is what
        // gives the node to elves, so any holder resists.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: EffectId.FromChampions(effectValue),
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile, targetRace: Race.Human);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(KnownEffectIds.ElfResistance, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Null(result.EffectApplied);
    }

    [Fact]
    public void HalfElfResistanceSpendsItsDieWhateverEffectIsPending()
    {
        // effhndlr.pas:902: RollDice(1, 100) is drawn every time the
        // handler runs, before NullifyAttack tests the effect.
        int DrawsWith(bool resistant)
        {
            var profile = new CombatSpellProfile(
                new(SpellKind.ProtectionFromGoodRadius),
                0,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Helpless,
                EffectDuration: 100);
            var (session, outcome) = CreateCast(profile);
            var target = session.GetCombatant(outcome.Target);
            if (resistant)
            {
                target.Character.AddEffect(
                    new(KnownEffectIds.HalfElfResistance, 0, 1, 0));
            }

            var random = new CountingRandom(50);
            new CombatSpellEffectDispatcher(new([profile]), random)
                .Dispatch(session, outcome);
            return random.Draws;
        }

        Assert.Equal(DrawsWith(false) + 1, DrawsWith(true));
    }

    [Theory]
    [InlineData((byte)95)]
    [InlineData((byte)18)]
    public void ElfResistancesNullifyOnlyEffectsElevenAndFiftyThree(
        byte resistance)
    {
        // effhndlr.pas:903-904, 1925-1926: NullifyAttack(11) and (53) only,
        // so effect 31 is never stopped, whatever the d100 shows.
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Helpless,
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile, targetRace: Race.HalfElf);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(EffectId.FromChampions(resistance), 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Helpless, result.EffectApplied);
    }

    [Fact]
    public void CursedEffectAddsTimedCurse()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.BestowCurse1),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Cursed,
            EffectDuration: 100,
            EffectStrength: 36);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Cursed, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Cursed));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Cursed).Duration);
    }

    [Fact]
    public void ConfusionSpellAddsEffectWithoutTriggeringConditionEarly()
    {
        // The source spell application adds effect 35; its d100 handler
        // runs only from condition 21 during a turn.
        var profile = new CombatSpellProfile(
            new(SpellKind.Strength),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Confusion,
            EffectDuration: 100,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Confusion, result.EffectApplied);
        Assert.True(target.Character.HasEffect(
            KnownEffectIds.Confusion));
        Assert.False(target.Character.HasEffect(KnownEffectIds.Fear));
        Assert.False(target.Character.HasEffect(KnownEffectIds.Helpless));
        Assert.False(target.Character.HasEffect(KnownEffectIds.Berserk));
        Assert.False(result.BerserkApplied);
    }

    [Fact]
    public void BerserkSpellAppliesBoundedCombatState()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.DetectMagicDruid),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Berserk,
            EffectDuration: 100,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(100))
            .Dispatch(session, outcome);

        Assert.True(result.BerserkApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Berserk));
        Assert.Equal(1, target.Character.Runtime.QuickFight);
    }

    [Fact]
    public void ConfusedBerserkSpellEffectAddsTimedEffect()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.Strength),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.ConfusedBerserk,
            EffectDuration: 100,
            EffectStrength: 2);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.ConfusedBerserk, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.ConfusedBerserk));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.ConfusedBerserk).Duration);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void BlessAndCurseAddTimedEffect(byte effectId)
    {
        // effhndlr.pas:752-765 Bless/Curse alter roll/morale behavior.
        var profile = new CombatSpellProfile(
            SpellId.FromChampions(effectId),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: EffectId.FromChampions(effectId),
            EffectDuration: 100,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(EffectId.FromChampions(effectId), result.EffectApplied);
        Assert.True(target.Character.HasEffect(EffectId.FromChampions(effectId)));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id.ChampionsNumber == effectId).Duration);
    }

    [Fact]
    public void BlindSpellEffectAddsTimedBlindEffect()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.CauseBlindness),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Blind,
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Blind, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Blind));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Blind).Duration);
    }

    [Fact]
    public void DiseasedSpellEffectAddsTimedEffect()
    {
        // effhndlr.pas:1064 delegates disease Strength/HP handlers.
        var profile = new CombatSpellProfile(
            new(SpellKind.CureDisease),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Diseased,
            EffectDuration: 100,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Diseased, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Diseased));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Diseased).Duration);
    }

    [Fact]
    public void SlowSpellEffectAddsTimedSlowEffect()
    {
        // effhndlr.pas:1240 shifts movement/attack multiplier once.
        var profile = new CombatSpellProfile(
            new(SpellKind.Slow),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Slowed,
            EffectDuration: 100,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Slowed, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Slowed));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Slowed).Duration);
    }

    [Fact]
    public void HasteSpellEffectAddsTimedHasteEffect()
    {
        // fxengine.pas:636-655 AddEffect links the node and runs no
        // handler. EffHasted (effhndlr.pas:1124-1132) then sets strength
        // $10, prints 'ages' and ages on the first condition-18 trigger
        // (fxengine.pas:459-461) only.
        var profile = new CombatSpellProfile(
            new(SpellKind.Haste),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Hasted,
            EffectDuration: 100,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Hasted, result.EffectApplied);
        var haste = Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Hasted);
        Assert.Equal(100, haste.Duration);
        Assert.Equal(0x01, haste.Strength);
        Assert.Equal(0, target.Character.Identity.Age);
        _ = session.TakeEvents();

        _ = CombatEffectConditionService.ApplyRateCondition(
            target, 2, EffectModifierKind.AttackRate);
        _ = CombatEffectConditionService.ApplyRateCondition(
            target, 2, EffectModifierKind.AttackRate);

        Assert.Equal(0x11, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Hasted).Strength);
        Assert.Equal(1, target.Character.Identity.Age);
        Assert.Single(
            session.TakeEvents().OfType<CombatCreatureMessageEvent>(),
            message => message.Text == "ages");

        new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);
        _ = CombatEffectConditionService.ApplyRateCondition(
            target, 2, EffectModifierKind.AttackRate);
        Assert.Equal(1, target.Character.Identity.Age);
        Assert.Equal(2, target.Character.Effects.Count(
            effect => effect.Id == KnownEffectIds.Hasted));
    }

    [Fact]
    public void BlinkingSpellEffectAddsTimedBlinkEffect()
    {
        // effhndlr.pas:1116-1122 sets Blink target veto context.
        var profile = new CombatSpellProfile(
            new(SpellKind.BlinkMage),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Blinking,
            EffectDuration: 100,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Blinking, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Blinking));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Blinking).Duration);
    }

    [Fact]
    public void AnimatedSpellEffectAddsTimedEffect()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.AnimateDead),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Animated,
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Animated, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Animated));
    }

    [Fact]
    public void HelplessSpellEffectAddsTimedEffectAndEndsActionsAtTheTargetsNextTurnStart()
    {
        // magic.pas:870-872 and fxengine.pas:637-655, 1035-1052: the cast adds
        // the node and runs no handler; EffHelpless (effhndlr.pas:734-740)
        // runs when condition 7 fires at the target's turn start
        // (combat.pas:200, fxengine.pas:405-406).
        var profile = new CombatSpellProfile(
            new(SpellKind.HoldPersonMage),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Helpless,
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Initiative = 5;
        target.Movement = 12;

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Helpless, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Helpless));
        Assert.Equal(5, target.Initiative);
        Assert.Equal(12, target.Movement);

        new CombatEffectConditionService(new FixedRandom(1))
            .Dispatch(session, target, 7);

        Assert.Equal(0, target.Initiative);
        Assert.Equal(0, target.Movement);
    }

    [Fact]
    public void SaveNegatesConfiguredEffect()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.ProtectionFromGoodRadius),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Helpless,
            SaveType: 0,
            SaveNegates: true);
        var (session, outcome) = CreateCast(profile);
        session.GetCombatant(outcome.Target).Character.SavingThrows.Set(0, 1);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(20))
            .Dispatch(session, outcome);

        Assert.Null(result.EffectApplied);
        Assert.False(session.GetCombatant(outcome.Target).Character
            .HasEffect(KnownEffectIds.Helpless));
    }

    [Fact]
    public void CoughingDisablesActionsAndLowersArmorClassAtTheTurnStart()
    {
        // magic.pas:870-872 and fxengine.pas:637-655, 1035-1052: the cast
        // only adds the node. EffCoughing (effhndlr.pas:1021-1032) runs at
        // the turn start through condition 15 (fxengine.pas:450): it
        // prints 'is coughing' while item use is allowed, clears cast/item
        // use, and acCur[1] 55 (armor class 5) is above 52, so it drops by
        // 2 to 53 (armor class 7) and acCur[0] takes it.
        var profile = new CombatSpellProfile(
            new(SpellKind.Invisibility),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Coughing,
            EffectDuration: 3,
            EffectStrength: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.CanCast = true;
        target.CanUseItem = true;
        target.Character.Runtime.FrontArmorClass = 3;
        target.Character.Runtime.RearArmorClass = 5;
        target.RearArmorClass = 5;

        var result = new CombatSpellEffectDispatcher(new([profile]), new FixedRandom(1))
        .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Coughing, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Coughing));
        Assert.True(target.CanCast);
        Assert.True(target.CanUseItem);
        Assert.Equal(5, target.GetRearArmorClass());
        session.TakeEvents();

        new CombatEffectConditionService(new FixedRandom(1))
        .Dispatch(session, target, 15);

        Assert.False(target.CanCast);
        Assert.False(target.CanUseItem);
        Assert.Equal(7, target.FrontArmorClass);
        Assert.Equal(7, target.GetRearArmorClass());
        Assert.Contains(
            session.TakeEvents(),
            evt => evt is CombatCreatureMessageEvent
            {
                Text: "is coughing",
                Pause: true,
            });
    }

    [Theory]
    [InlineData(15, true)]
    [InlineData(88, false)]
    public void MinorGlobeNullifiesOnlySpellsBelowLevelFour(
        byte spellId,
        bool nullified)
    {
        // effhndlr.pas:1402-1405 requires currentSpell level < 4.
        var profile = new CombatSpellProfile(
            SpellId.FromChampions(spellId),
            0,
            6,
            EffectKind: CombatSpellEffectKind.Damage,
            DiceCount: 1,
            DiceSides: 6);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(KnownEffectIds.MinorGlobe, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(3))
            .Dispatch(session, outcome);

        Assert.Equal(nullified ? 0 : 3, result.AmountRolled);
        Assert.Equal(nullified ? 0 : 3, result.AmountApplied);
        Assert.Equal(nullified, result.MinorGlobeNullified);
    }

    [Fact]
    public void InvisibilitySpellEffectAddsTimedInvisibility()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.Invisibility),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Invisibility,
            EffectDuration: 100);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.Invisibility, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Invisibility));
        Assert.Equal(100, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Invisibility).Duration);
    }

    [Fact]
    public void LastingInvisibilityAddsMaximumDurationInvisibility()
    {
        // effhndlr.pas:2021-2024 adds effect 25 with 255/255.
        var profile = new CombatSpellProfile(
            new((SpellKind)108),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.LastingInvisibility,
            EffectDuration: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.LastingInvisibility, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Invisibility));
        Assert.Equal(255, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Invisibility).Duration);
    }

    [Fact]
    public void RenewInvisibilityAddsInvisibilityForTwelveUnits()
    {
        // effhndlr.pas:1326-1328 adds effect 25 duration12.
        var profile = new CombatSpellProfile(
            new(SpellKind.Restoration),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.RenewInvisibility,
            EffectDuration: 10);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.RenewInvisibility, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Invisibility));
        Assert.Equal(12, Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Invisibility).Duration);
    }

    [Theory]
    [InlineData(CreatureStatus.Dead)]
    [InlineData(CreatureStatus.Dying)]
    [InlineData(CreatureStatus.Unconscious)]
    [InlineData(CreatureStatus.Stoned)]
    [InlineData(CreatureStatus.Gone)]
    [InlineData(CreatureStatus.Exploded)]
    public void ReviveAsMadRestoresDownCreatureAndAnimatedEffects(
        CreatureStatus status)
    {
        // effhndlr.pas:860-873 revives a down creature at 20 HP,
        // adds effects 32/48/57/58, removes 13, and clears memorized spells.
        var profile = new CombatSpellProfile(
            new(SpellKind.Reduce),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.ReviveAsMad);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.Status = status;
        target.Character.InPlay = false;
        target.Character.CurrentHitPoints = 0;
        target.Character.MaximumHitPoints = 20;
        target.Character.Spells.SetMemorized(0, new(SpellKind.ProtectionFromGoodCleric));
        target.Character.Spells.SetMemorized(57, new(SpellKind.Enlarge), pending: true);
        target.Character.AddEffect(new(
            KnownEffectIds.ReviveAsMad,
            0,
            255,
            0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.ReviveAsMad, result.EffectApplied);
        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
        Assert.True(target.Character.InPlay);
        Assert.Equal(20, target.Character.CurrentHitPoints);
        Assert.False(target.Character.HasEffect(KnownEffectIds.ReviveAsMad));
        Assert.True(target.Character.HasEffect(KnownEffectIds.Animated));
        Assert.True(target.Character.HasEffect(KnownEffectIds.Immolate));
        Assert.True(target.Character.HasEffect(KnownEffectIds.CombatBonus));
        Assert.True(target.Character.HasEffect(KnownEffectIds.EndTransformation));
        Assert.True(target.Character.Spells.Memorized.All(spell => spell is null));
    }

    [Fact]
    public void ReviveAsMadDoesNothingToOkayCreature()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.Reduce),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.ReviveAsMad);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.Status = CreatureStatus.Okay;
        target.Character.AddEffect(new(
            KnownEffectIds.ReviveAsMad,
            0,
            255,
            0));

        new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.True(target.Character.HasEffect(KnownEffectIds.ReviveAsMad));
        Assert.False(target.Character.HasEffect(KnownEffectIds.Animated));
    }

    [Fact]
    public void SpiritualHammerAddsOnePlusItemAndEffect()
    {
        // effhndlr.pas:937-975 adds effect 23 item type 6
        // with name IDs and plus 1, then readies it if no weapon.
        var profile = new CombatSpellProfile(
            new(SpellKind.HoldPersonCleric),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.SpiritualHammer,
            OnRemove: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.SpiritualHammer, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.SpiritualHammer));
        var hammer = Assert.Single(target.Character.Inventory,
            item => item.Type.Value == 6 && item.ThirdNameId == 121);
        Assert.Equal(1, hammer.Plus);
        // SOURCE DEFECT: the Pascal follow-up search advances past the
        // newly appended tail item, so the readied branch sees nil.
        Assert.False(hammer.Equipped);
    }

    [Fact]
    public void SpiritualHammerDoesNotDuplicateExistingHammer()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.HoldPersonCleric),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.SpiritualHammer,
            OnRemove: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddItem(new(
            new(99),
            "Existing Spiritual Hammer",
            KnownItemTypes.SpiritualHammer,
            new StandardItemData(0, KnownEffectIds.SpiritualHammer.ChampionsNumber, 0x80),
            thirdNameId: 121)
        {
            Plus = 1,
        });

        new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Single(target.Character.Inventory,
            item => item.Type == KnownItemTypes.SpiritualHammer &&
                item.ThirdNameId == 121);
    }

    [Fact]
    public void ImmolateDealsD6ToEachAdjacentInPlayCreature()
    {
        // effhndlr.pas:1278-1293: 1d6 damage is applied to every
        // in-play creature adjacent to the immolating creature. The
        // carrier spell has an area below 8, so Begin builds no radius
        // target list (cbtacts.pas:1201-1210).
        var profile = new CombatSpellProfile(
            new(SpellKind.HoldPersonCleric),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.Immolate);
        var (session, outcome) = CreateCast(profile);
        var emitter = session.GetCombatant(outcome.Target);
        var nearby = session.GetCombatant(outcome.Caster);
        nearby.Character.CurrentHitPoints = 20;
        nearby.Character.MaximumHitPoints = 20;

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(6))
            .Dispatch(session, outcome);

        Assert.Equal(6, result.ImmolateDamage![nearby.Character.Identity.Id]);
        Assert.Equal(14, nearby.Character.CurrentHitPoints);
    }

    [Fact]
    public void ZapNearbyEnemyDealsTwoD6ToFirstAdjacentEnemyAndEndsActions()
    {
        // effhndlr.pas:1440-1469 finds the first opposing adjacent creature,
        // deals 2d6, and calls EndActions on the emitter.
        var profile = new CombatSpellProfile(
            new(SpellKind.CauseSeriousWounds),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.ZapNearbyEnemy);
        var (session, outcome) = CreateCast(profile);
        var emitter = session.GetCombatant(outcome.Target);
        var enemy = session.GetCombatant(outcome.Caster);
        enemy.Character.CurrentHitPoints = 20;
        enemy.Character.MaximumHitPoints = 20;
        emitter.Initiative = 5;
        emitter.Movement = 6;

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new SequenceRandom(6, 6))
            .Dispatch(session, outcome);

        Assert.Equal(enemy.Character.Identity.Id, result.ZapNearbyTarget);
        Assert.Equal(12, result.ZapNearbyDamage);
        Assert.Equal(8, enemy.Character.CurrentHitPoints);
        Assert.Equal(0, emitter.Initiative);
        Assert.Equal(0, emitter.Movement);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void CreateAcidPoolAddsTimedEffectAtDownCreaturePosition(byte die)
    {
        // effhndlr.pas:1522-1569 creates effect 80 for 1d6
        // only when the creature is down or out of play.
        var profile = new CombatSpellProfile(
            new(SpellKind.SticksToSnakes),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.CreateAcidPool);
        var (session, outcome) = CreateCast(profile);
        var creature = session.GetCombatant(outcome.Target);
        creature.Character.CurrentHitPoints = 0;
        creature.Character.InPlay = false;

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(die))
            .Dispatch(session, outcome);

        Assert.Equal(creature.Position, result.AcidPoolPosition);
        Assert.Equal(die, result.AcidPoolDuration);
        Assert.True(creature.Character.HasEffect(
            KnownEffectIds.RemoveAcidPool));
    }

    [Fact]
    public void CreateAcidPoolCountsOnlyPoolsOwnedByCreature()
    {
        // effhndlr.pas:1522-1538 counts only existing acid pools whose owner
        // is the creature, not pool nodes owned by other creatures.
        var profile = new CombatSpellProfile(
            new(SpellKind.SticksToSnakes),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.CreateAcidPool);
        var (session, outcome) = CreateCast(profile);
        var creature = session.GetCombatant(outcome.Target);
        var other = session.GetCombatant(outcome.Caster);
        creature.Character.CurrentHitPoints = 0;
        creature.Character.InPlay = false;
        creature.Character.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            5,
            0,
            1));
        creature.Character.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            5,
            0,
            1));
        other.Character.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            5,
            0,
            1));

        new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(6))
            .Dispatch(session, outcome);

        var pool = Assert.Single(
            creature.Character.Effects,
            effect => effect.Id == KnownEffectIds.RemoveAcidPool &&
                effect.Duration == 6 &&
                effect.Strength == 2);
        Assert.Equal(2, pool.Strength);
    }

    [Fact]
    public void CreateAcidPoolDoesNothingForInPlayCreature()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.SticksToSnakes),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.CreateAcidPool);
        var (session, outcome) = CreateCast(profile);
        var creature = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(6))
            .Dispatch(session, outcome);

        Assert.Null(result.AcidPoolPosition);
        Assert.False(creature.Character.HasEffect(
            KnownEffectIds.RemoveAcidPool));
    }

    [Fact]
    public void EffectlessSpellReturnsCompletedNoOp()
    {
        var profile = new CombatSpellProfile(new(SpellKind.Spell99), 0, 6);
        var (session, outcome) = CreateCast(profile);

        Assert.NotNull(new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome));
    }

    [Fact]
    public void SlowPoisonHandlerAddsPeriodicPoisonDamage()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.SlowPoison),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.SlowPoison,
            EffectDuration: 3_780,
            EffectStrength: 255,
            OnRemove: 1);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.SlowPoison, result.EffectApplied);
        Assert.True(target.Character.HasEffect(KnownEffectIds.SlowPoison));
        Assert.True(target.Character.HasEffect(KnownEffectIds.PoisonDamage));
    }

    [Fact]
    public void DragonFearTerrifiesAdjacentEnemyThatFailsSave()
    {
        // effhndlr.pas:409-415 frightens opposing adjacent creatures
        // that fail a type-4 saving throw and are not protected by effect 92.
        var profile = new CombatSpellProfile(
            new(SpellKind.CauseCriticalWounds),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.DragonFear);
        var (session, outcome) = CreateCast(profile);
        var dragon = session.GetCombatant(outcome.Target);
        var adjacentEnemy = session.GetCombatant(outcome.Caster);
        adjacentEnemy.Character.SavingThrows.Set(4, 20);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.DragonFear, result.EffectApplied);
        Assert.Equal(
            new[] { adjacentEnemy.Character.Identity.Id },
            result.DragonFearAffectedCharacterIds);
        Assert.True(adjacentEnemy.Character.HasEffect(KnownEffectIds.Fear));
        Assert.True(adjacentEnemy.Panicked);
        Assert.Null(adjacentEnemy.Target);
        Assert.Equal(1, adjacentEnemy.Character.Runtime.QuickFight);
        Assert.Equal(0xb3, adjacentEnemy.Character.Identity.Npc);
    }

    [Fact]
    public void DragonFearRecordsTerrifiedMessage()
    {
        // effhndlr.pas:1613 AddEffectWithMessage(..., 'is terrified')
        // prints through PrintNameStringAnim (fxengine.pas:1051-1052).
        var profile = new CombatSpellProfile(
            new(SpellKind.CauseCriticalWounds),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.DragonFear);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Caster);
        target.Character.SavingThrows.Set(4, 20);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Contains(
            result.Events,
            evt => evt is CombatEffectMessageEvent
            {
                Text: "is terrified",
            } message &&
            message.Creature == target.Character.Identity.Id);
        var fear = Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Fear);
        Assert.Equal(1, fear.OnRemove);
        Assert.Equal(0, fear.Strength);
    }

    [Fact]
    public void DragonFearLeavesFearStateOffWhenConditionNineStopsTheEffect()
    {
        // fxengine.pas:1043-1044 prints 'is Unaffected' and adds nothing;
        // effhndlr.pas:1614 then sets the fear state only when the target
        // holds effect 111.
        var profile = new CombatSpellProfile(
            new(SpellKind.CauseCriticalWounds),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.DragonFear);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Caster);
        target.Character.SavingThrows.Set(4, 20);
        target.Character.Runtime.MagicResistance = 100;

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Fear));
        Assert.False(target.Panicked);
        Assert.Contains(
            result.Events,
            evt => evt is CombatCreatureMessageEvent
            {
                Text: "is Unaffected",
            });
    }

    [Fact]
    public void DragonFearHonorsNoFearEffectProtection()
    {
        // effhndlr.pas:409-411 skips targets carrying effect 92.
        var profile = new CombatSpellProfile(
            new(SpellKind.CauseCriticalWounds),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.DragonFear);
        var (session, outcome) = CreateCast(profile);
        var dragon = session.GetCombatant(outcome.Target);
        var adjacentEnemy = session.GetCombatant(outcome.Caster);
        adjacentEnemy.Character.AddEffect(new(
            KnownEffectIds.GenericNoOpNinetyTwo,
            0,
            1,
            0));

        new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.False(adjacentEnemy.Character.HasEffect(KnownEffectIds.Fear));
        Assert.False(adjacentEnemy.Panicked);
    }

    [Theory]
    [InlineData((byte)7, true)]
    [InlineData((byte)8, false)]
    [InlineData((byte)15, true)]
    public void ReflectSpellUsesAreaAndD10Rules(byte area, bool expectedReflection)
    {
        // effhndlr.pas:402-407 reflects on d10=1 for area<8,
        // and always reflects for area>14.
        var profile = new CombatSpellProfile(
            new(SpellKind.CureCriticalWounds),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.ReflectSpell,
            Area: area);
        var (session, outcome) = CreateCast(profile);
        var target = session.GetCombatant(outcome.Target);
        target.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 1, 0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(
            expectedReflection ? outcome.Caster : null,
            result.ReflectedTarget);
        Assert.Equal(
            expectedReflection ? outcome.Caster : null,
            result.ReflectedCast?.Target);
        // effhndlr.pas:1584, 1590-1594: the message and the icon flight to
        // the caster. Only the reflecting case is asserted: spell 71's own
        // table area also feeds condition 9 here, which may reflect on the
        // d10 for the area-8 profile.
        if (expectedReflection)
        {
            Assert.Contains(
                new CombatCreatureMessageEvent(
                    outcome.Target,
                    "reflects the spell"),
                result.Events);
            Assert.Contains(
                new CombatReflectedSpellFlightEvent(
                    outcome.Target,
                    outcome.Caster),
                result.Events);
        }
    }

    [Fact]
    public void GateInDeadAlliesRevivesRemovedEnemyUnderHalfHitPoints()
    {
        // effhndlr.pas:1646-1724: below half HP the first removed
        // creature in list order (the caster, at index 0) is gated in
        // around the first creature of the other side, which is itself
        // at (1,1); direction 0 (gdconsts.pas:482-486) gives (1,0), an
        // empty terrain-23 cell (line 1697).
        var profile = new CombatSpellProfile(
            new(SpellKind.SlayLiving),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.GateInDeadAllies);
        var (session, outcome) = CreateCast(
            profile,
            arenaMap: new CombatArenaState());
        var creature = session.GetCombatant(outcome.Target);
        var removed = session.GetCombatant(outcome.Caster);
        creature.Character.CurrentHitPoints = 5;
        creature.Character.MaximumHitPoints = 20;
        removed.Character.Status = CreatureStatus.Removed;
        removed.Character.InPlay = false;
        creature.Character.AddEffect(new(
            KnownEffectIds.GateInDeadAllies,
            0,
            255,
            0));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(
            new[] { removed.Character.Identity.Id },
            result.GatedInCharacterIds);
        Assert.Equal(CreatureStatus.Okay, removed.Character.Status);
        Assert.True(removed.Character.InPlay);
        Assert.Equal(20, removed.Character.CurrentHitPoints);
        Assert.Equal(new CombatPosition(1, 0), removed.Position);
        Assert.False(creature.Character.HasEffect(
            KnownEffectIds.GateInDeadAllies));
    }

    [Fact]
    public void EvilStenchAddsEmitterAttackPenaltyWhenAdjacentEnemyFailsSave()
    {
        // effhndlr.pas:1747-1764: a failed type-4 save adds
        // effect 118 to the stench emitter, not the affected enemy.
        var profile = new CombatSpellProfile(
            new(SpellKind.FaerieFire),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.EvilStench);
        var (session, outcome) = CreateCast(profile);
        var emitter = session.GetCombatant(outcome.Target);
        var enemy = session.GetCombatant(outcome.Caster);
        enemy.Character.SavingThrows.Set(4, 20);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Equal(
            new[] { enemy.Character.Identity.Id },
            result.StenchAffectedCharacterIds);
        Assert.True(emitter.Character.HasEffect(
            KnownEffectIds.AttackPenaltyTwo));
        Assert.False(enemy.Character.HasEffect(
            KnownEffectIds.AttackPenaltyTwo));
    }

    [Fact]
    public void FrightenAllEnemiesTerrifiesLowLevelOpponents()
    {
        // effhndlr.pas:1839-1867: level 0-3 targets gain Fear,
        // turn, and quick-fight control state.
        var profile = new CombatSpellProfile(
            new(SpellKind.Confusion),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.FrightenAllEnemies);
        var (session, outcome) = CreateCast(profile);
        var enemy = session.GetCombatant(outcome.Caster);
        enemy.Character.Progression.HighestLevel = 3;

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.True(enemy.Character.HasEffect(KnownEffectIds.Fear));
        Assert.Equal(
            new[] { enemy.Character.Identity.Id },
            result.FrightenedCharacterIds);
        Assert.True(enemy.Panicked);
        Assert.Null(enemy.Target);
        Assert.Equal(1, enemy.Character.Runtime.QuickFight);
        Assert.Equal(0xb3, enemy.Character.Identity.Npc);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(20, false)]
    public void FrightenAllEnemiesAddsAttackPenaltyToHigherLevelEnemyOnFailedSave(
        int roll,
        bool affected)
    {
        // effhndlr.pas:1839-1867: higher-level targets fail type-4
        // saves and receive effect 119.
        var profile = new CombatSpellProfile(
            new(SpellKind.Confusion),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.FrightenAllEnemies);
        var (session, outcome) = CreateCast(profile);
        var enemy = session.GetCombatant(outcome.Caster);
        enemy.Character.Progression.HighestLevel = 4;
        enemy.Character.SavingThrows.Set(4, 20);

        new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(roll))
            .Dispatch(session, outcome);

        Assert.Equal(
            affected,
            enemy.Character.HasEffect(KnownEffectIds.AttackPenaltyOne));
    }

    [Theory]
    [InlineData(3, "is terrified", 111)]
    [InlineData(4, "is afraid", 119)]
    public void FrightenAllEnemiesRecordsTheEffectMessage(
        int level,
        string text,
        int effectId)
    {
        // effhndlr.pas:1855 and 1860: AddEffectWithMessage with the
        // 'is terrified' / 'is afraid' message (fxengine.pas:1051-1052).
        var profile = new CombatSpellProfile(
            new(SpellKind.Confusion),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.FrightenAllEnemies);
        var (session, outcome) = CreateCast(profile);
        var enemy = session.GetCombatant(outcome.Caster);
        enemy.Character.Progression.HighestLevel = (sbyte)level;
        enemy.Character.SavingThrows.Set(4, 20);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.Contains(
            result.Events,
            evt => evt is CombatEffectMessageEvent message &&
                message.Text == text);
        var node = Assert.Single(
            enemy.Character.Effects,
            effect => effect.Id == EffectId.FromChampions((byte)effectId));
        Assert.Equal(255, node.Strength);
        Assert.Equal(1, node.OnRemove);
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(1, true)]
    public void EvilStenchUsesTypeFourSave(
        int roll,
        bool failsSave)
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.FaerieFire),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.EvilStench);
        var (session, outcome) = CreateCast(profile);
        var emitter = session.GetCombatant(outcome.Target);
        var enemy = session.GetCombatant(outcome.Caster);
        enemy.Character.SavingThrows.Set(4, 20);
        if (!failsSave)
        {
            enemy.Character.SavingThrows.Set(4, 1);
        }

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(roll))
            .Dispatch(session, outcome);

        Assert.Equal(
            failsSave ? 1 : 0,
            result.StenchAffectedCharacterIds!.Count);
        Assert.Equal(
            failsSave,
            emitter.Character.HasEffect(KnownEffectIds.AttackPenaltyTwo));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(20, false)]
    public void RandomDispelMagicTriggersOnlyOnNaturalOne(int roll, bool expected)
    {
        // effhndlr.pas:1632-1634: d20=1 dispatches spell 41.
        var profile = new CombatSpellProfile(
            new(SpellKind.FlameStrike),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.RandomDispelMagic);
        var (session, outcome) = CreateCast(profile);

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new FixedRandom(roll))
            .Dispatch(session, outcome);

        Assert.Equal(KnownEffectIds.RandomDispelMagic, result.EffectApplied);
        Assert.Equal(expected, result.DispelMagicTriggered);
    }

    [Fact]
    public void RandomDispelMagicNaturalOneDispelsTimedTargetEffect()
    {
        // effhndlr.pas:1632-1634 calls spell 41 on d20=1.
        // magic.pas:1602-1650 uses strength low nibble and caster level odds.
        var profile = new CombatSpellProfile(
            new(SpellKind.FlameStrike),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: KnownEffectIds.RandomDispelMagic);
        var (session, outcome) = CreateCast(profile);
        var caster = session.GetCombatant(outcome.Caster);
        var target = session.GetCombatant(outcome.Target);
        caster.Character.Progression.SetClassLevel(0, 10);
        target.Character.AddEffect(new(
            KnownEffectIds.Hasted,
            100,
            1,
            1));

        var result = new CombatSpellEffectDispatcher(
            new([profile]),
            new SequenceRandom(1, 50))
            .Dispatch(session, outcome);

        Assert.True(result.DispelMagicTriggered);
        Assert.Contains(
            KnownEffectIds.Hasted,
            result.DispelledEffectIds ?? []);
        Assert.False(target.Character.HasEffect(KnownEffectIds.Hasted));
    }

    [Fact]
    public void UnknownEffectHandlerFailsExplicitly()
    {
        var profile = new CombatSpellProfile(
            new(SpellKind.AnimateDeadDruid),
            0,
            6,
            EffectKind: CombatSpellEffectKind.AddEffect,
            Effect: new(EffectKind.MinusOneAttack));
        var (session, outcome) = CreateCast(profile);

        var error = Assert.Throws<InvalidOperationException>(
            () => new CombatSpellEffectDispatcher(
                new([profile]),
                new FixedRandom(1))
                .Dispatch(session, outcome));

        Assert.Contains("119", error.Message);
    }

    private static (CombatSession, CombatSpellCastOutcome) CreateCast(
        CombatSpellProfile profile,
        Race targetRace = Race.Human,
        ICombatArenaMap? arenaMap = null)
    {
        var caster = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var target = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy,
            targetRace);
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        caster.Character.Spells.SetMemorized(0, profile.Spell);
        var session = new CombatSession(
            [caster, target],
            new FixedRandom(1),
            arenaMap: arenaMap ?? new OpenArena());
        session.Start();
        session.BeginRound();
        var calculatedRange = KnownSpellDefinitions.All
            .FirstOrDefault(definition => definition.Id == profile.Spell) is
            { } definition
            ? (byte)MagicSpellRules.CalculateSpellRange(
                caster.Character,
                definition)
            : profile.Range;
        if (!MagicSpellRules.ClassCanCastSpell(
                caster.Character,
                profile.Spell,
                inCombat: true) ||
            calculatedRange != profile.Range)
        {
            return (
                session,
                new(
                    profile.Spell,
                    caster.Character.Identity.Id,
                    target.Character.Identity.Id,
                    false,
                    true));
        }

        var outcome = new CombatSpellCommand(new([profile]))
            .Begin(
                session,
                caster,
                target,
                profile.Spell);
        return (session, outcome);
    }

    private static (CombatSession, CombatSpellCastOutcome) CreateSourceCast(
        byte spellId,
        sbyte casterLevel)
    {
        var caster = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player);
        var target = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            casterLevel);
        caster.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var session = new CombatSession(
            [caster, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return (
            session,
            new(
                SpellId.FromChampions(spellId),
                caster.Character.Identity.Id,
                target.Character.Identity.Id,
                false,
                true));
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        Race race = Race.Human)
    {
        var character =
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    race,
                    CharacterClass.Mage,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 20,
                MaximumHitPoints = 20,
            };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                return minimumInclusive;
            }

            return Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
        }
    }

    private sealed class CountingRandom(int value) : IRandom
    {
        public int Draws { get; private set; }

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Draws++;
            return Math.Clamp(value, minimumInclusive, maximumInclusive);
        }
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
