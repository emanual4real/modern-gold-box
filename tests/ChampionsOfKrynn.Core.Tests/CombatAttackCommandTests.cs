using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAttackCommandTests
{
    [Fact]
    public void NaturalOneAlwaysMisses()
    {
        var (session, attacker, defender) = CreateEncounter();

        var result = Execute(session, attacker, defender, 5, 1);

        Assert.False(result.Hit);
        Assert.Equal(10, defender.Character.CurrentHitPoints);
        Assert.False(attacker.Attacked);
    }

    [Fact]
    public void NaturalTwentyAlwaysHitsAndAppliesDamage()
    {
        var (session, attacker, defender) = CreateEncounter();

        var result = Execute(session, attacker, defender, 4, 20);

        Assert.True(result.Hit);
        Assert.Equal(4, result.DamageApplied);
        Assert.Equal(6, defender.Character.CurrentHitPoints);
        Assert.True(attacker.Attacked);
        Assert.Equal(defender.Character.Identity.Id, attacker.TargetId);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void AttackerlessRollUsesNaturalOneAndTwentyRules(
        int roll,
        bool expected)
    {
        var (_, _, defender) = CreateEncounter();
        defender.Character.Progression = new()
        {
            BaseArmorClass = 10,
        };

        var result = new CombatAttackCommand(
            new FixedRandom(roll))
            .RollNoAttacker(
                defender,
                20);

        Assert.Equal(expected, result);
    }

    // fxengine.pas:548-559 AttackRollNoAttacker: only the defender's
    // condition 16 adjusts the roll; effect 118 is a condition-10 handler
    // (fxengine.pas:419) and does not run. 12 + 18 = 30 is not above 30;
    // 12 + 19 is.
    [Fact]
    public void AttackerlessRollUsesStrictComparisonAndOnlyConditionSixteen()
    {
        var (_, _, defender) = CreateEncounter();
        defender.Character.Progression = new()
        {
            BaseArmorClass = 30,
        };
        defender.Character.AddEffect(new(
            KnownEffectIds.AttackPenaltyTwo,
            0,
            1,
            0));
        var command = new CombatAttackCommand(
            new FixedRandom(12));

        Assert.False(command.RollNoAttacker(defender, 18));
        Assert.True(command.RollNoAttacker(defender, 19));
    }

    // fxengine.pas:557: AC 10 is stored as 50, so 12 + 38 is not above it
    // and 12 + 39 is.
    [Fact]
    public void AttackerlessRollComparesAgainstTheStoredArmorClass()
    {
        var (_, _, defender) = CreateEncounter();
        defender.Character.Progression = new()
        {
            BaseArmorClass = 10,
        };
        var command = new CombatAttackCommand(
            new FixedRandom(12));

        Assert.False(command.RollNoAttacker(defender, 38));
        Assert.True(command.RollNoAttacker(defender, 39));
    }

    [Fact]
    public void AttackRemovesAllAttackerInvisibilityNodes()
    {
        // fxengine.pas:682-687 removes every effect 25 before AttackRoll.
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.AddEffect(new(
            KnownEffectIds.Invisibility,
            10,
            1,
            0));
        attacker.Character.AddEffect(new(
            KnownEffectIds.Invisibility,
            20,
            2,
            0));

        Execute(session, attacker, defender, 1, 20);

        Assert.False(attacker.Character.HasEffect(
            KnownEffectIds.Invisibility));
    }

    [Fact]
    public void WeaponDamageIsNeverBelowZero()
    {
        // Decided by the user 2026-12-25: 1 - 2 is 0 damage. The source's
        // Byte currentDamage wraps to 255 (cbtacts.pas:272-286).
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(
            2,
            1,
            2,
            DamageModifier: -2));

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 1))
            .ExecuteEquipped(
                session,
                attacker,
                defender);

        Assert.True(result.Hit);
        Assert.Equal(0, result.DamageRolled);
        Assert.Equal(0, result.DamageApplied);
    }

    [Fact]
    public void EquippedAttackWithOnlySecondPhaseAttacksLeftStillSwings()
    {
        // cbtacts.pas:838-841, 921: curAtt[1] = 0 with curAtt[2] > 0.
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 2));
        attacker.AttacksLeft1 = 0;
        attacker.AttacksLeft2 = 1;
        attacker.AttackForm = 2;

        var result = new CombatAttackCommand(new SequenceRandom(20, 1))
            .ExecuteEquipped(session, attacker, defender);

        Assert.Equal(1, result.AttacksAttempted);
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
    }

    [Fact]
    public void HitUsesThac0AgainstArmorClass()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Progression = new()
        {
            BaseThac0 = 45,
            BaseArmorClass = 0,
            MovementBase = 12,
        };
        defender.Character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = 7,
            MovementBase = 12,
        };

        var result = Execute(session, attacker, defender, 1, 8);

        Assert.True(result.Hit);
    }

    [Fact]
    public void NegativeArmorClassRaisesTheHitThreshold()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Progression = new()
        {
            BaseThac0 = 45,
            MovementBase = 12,
        };
        defender.Character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = -5,
            MovementBase = 12,
        };

        var result = Execute(session, attacker, defender, 1, 10);

        Assert.False(result.Hit);
    }

    [Fact]
    public void ActiveEffectCanChangeAttackHit()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.AddEffect(new(new(EffectKind.EvilStenchPenalty), 0, 1, 0));
        attacker.Character.Progression = new()
        {
            BaseThac0 = 45,
            BaseArmorClass = 10,
            MovementBase = 12,
        };
        defender.Character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = 10,
            MovementBase = 12,
        };

        var result = Execute(session, attacker, defender, 1, 5);

        Assert.False(result.Hit);
    }

    [Fact]
    public void DuplicateAttackPenaltyDoesNotChangeHitThresholdTwice()
    {
        // fxengine.pas:419,568-584 and effhndlr.pas:2099-2102:
        // roll 7 + THAC0 45 - 2 equals 60 - AC 10 and hits.
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.AddEffect(new(new(EffectKind.EvilStenchPenalty), 0, 1, 0));
        attacker.Character.AddEffect(new(new(EffectKind.EvilStenchPenalty), 0, 1, 0));
        attacker.Character.Progression = new() { BaseThac0 = 45, MovementBase = 12 };
        defender.Character.Progression = new() { BaseArmorClass = 10, MovementBase = 12 };

        var result = Execute(session, attacker, defender, 1, 7);

        Assert.True(result.Hit);
        Assert.Equal(1, result.DamageApplied);
    }

    [Fact]
    public void ExactZeroHitPointsMakesDefenderUnconscious()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 4;

        var result = Execute(session, attacker, defender, 4, 20);

        Assert.Equal(CreatureStatus.Unconscious, result.DefenderStatus);
        Assert.False(defender.Character.InPlay);
        Assert.Equal(0, defender.Initiative);
    }

    [Fact]
    public void OverkillUpToNineMakesDefenderDying()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;

        var result = Execute(session, attacker, defender, 10, 20);

        Assert.Equal(CreatureStatus.Dying, result.DefenderStatus);
        Assert.Equal(9, result.Overkill);
    }

    [Fact]
    public void OverkillPastNineKillsDefender()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;

        var result = Execute(session, attacker, defender, 11, 20);

        Assert.Equal(CreatureStatus.Dead, result.DefenderStatus);
        Assert.Equal(0, result.Overkill);
    }

    [Fact]
    public void AnimatedDefenderIsKilledAtZeroHitPoints()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Status = CreatureStatus.Animated;
        defender.Character.CurrentHitPoints = 2;

        var result = Execute(session, attacker, defender, 2, 20);

        Assert.Equal(CreatureStatus.Dead, result.DefenderStatus);
    }

    [Fact]
    public void RejectsNonAdjacentMeleeTarget()
    {
        var (session, attacker, defender) = CreateEncounter();
        session.TryMove(defender.Character.Identity.Id, new(3, 1));

        Assert.Throws<InvalidOperationException>(
            () => Execute(session, attacker, defender, 1, 20));
    }

    [Fact]
    public void WeaponProfileRollsMultipleAttacksAndDamageDice()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 20;
        attacker.PrimaryHalfAttackRate = 4;
        session.End();
        session.Start();
        session.BeginRound();
        var random = new SequenceRandom(20, 4, 20, 4);

        var result = new CombatAttackCommand(random).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(2, 1, 8, 1));

        Assert.Equal(2, result.AttacksAttempted);
        Assert.Equal(2, result.Hits);
        Assert.Equal(10, result.DamageRolled);
        Assert.Equal(10, result.DamageApplied);
        Assert.Equal(0, attacker.Initiative);
        Assert.Equal(0, attacker.Movement);
    }

    [Fact]
    public void WeaponProfileStopsAfterDefenderGoesDown()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;
        var random = new SequenceRandom(20, 1);

        var result = new CombatAttackCommand(random).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(3, 1, 4));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.False(defender.IsInPlay);
    }

    [Fact]
    public void MirrorImageNullifiesHitAndDecrementsFirstNode()
    {
        // effhndlr.pas:1002-1012 rolls 1..(strength div16)+1,
        // and decrements/removes only the first matching node.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 16, 0));
        defender.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 16, 0));

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 2, 2))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.True(result.Hit);
        Assert.Equal(1, result.Hits);
        Assert.Equal(2, result.DamageRolled);
        Assert.Equal(0, result.DamageApplied);
        Assert.Equal(10, defender.Character.CurrentHitPoints);
        Assert.Equal(31, defender.Character.Effects
            .Where(effect => effect.Id == KnownEffectIds.MirrorImage)
            .Sum(effect => effect.Strength));
    }

    [Fact]
    public void MirrorImageLossPrintsLostAnImageBeforeTheZeroPointHit()
    {
        // effhndlr.pas:1007-1008 EffMirrorImage: NullifyAttack(0), then
        // 'lost an image' at row 10 with the effect pause, inside
        // CalcWeaponDamage (cbtacts.pas:280) after the hit sound (line
        // 844); ProcessAttackResult then prints the zero-point hit.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 16, 0));

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 2, 2))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        var attackerId = attacker.Character.Identity.Id;
        var defenderId = defender.Character.Identity.Id;
        Assert.Equal(
            new CombatEvent[]
            {
                new CombatSoundEvent(CombatSoundCue.Hit),
                new CombatCreatureMessageEvent(
                    defenderId,
                    "lost an image",
                    Pause: true),
                new CombatAttackEvent(
                    attackerId,
                    defenderId,
                    CombatAttackManner.Normal,
                    Hit: true,
                    ShownDamage: 0),
            },
            result.Events.Skip(2).SkipLast(1));
    }

    [Fact]
    public void MirrorImageThatHoldsPrintsNothing()
    {
        // effhndlr.pas:1006: a roll of 1 keeps the image and prints nothing.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 16, 0));

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 2, 1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.Equal(2, result.DamageApplied);
        Assert.DoesNotContain(
            result.Events,
            item => item is CombatCreatureMessageEvent);
    }

    [Fact]
    public void HitOnGoneDefenderMarksTheAttackLineSkippedAndGoesDown()
    {
        // cbtacts.pas:334 reads the status after InflictDamage, which keeps
        // a Gone status and takes the creature out of play
        // (charhlp.pas:1321-1335); line 347 then reports "goes down".
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Status = CreatureStatus.Gone;

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 2))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        var attack = Assert.Single(result.Events.OfType<CombatAttackEvent>());
        Assert.True(attack.Hit);
        Assert.True(attack.DefenderGone);
        Assert.Equal(
            CreatureStatus.Gone,
            Assert.Single(result.Events.OfType<CombatGoesDownEvent>()).Status);
    }

    [Fact]
    public void MissOnGoneDefenderMarksTheAttackLineSkipped()
    {
        // cbtacts.pas:334: the check also covers "and Misses".
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Status = CreatureStatus.Gone;

        var result = new CombatAttackCommand(
            new SequenceRandom(1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        var attack = Assert.Single(result.Events.OfType<CombatAttackEvent>());
        Assert.False(attack.Hit);
        Assert.True(attack.DefenderGone);
    }

    [Fact]
    public void OkayDefenderKeepsTheAttackLine()
    {
        var (session, attacker, defender) = CreateEncounter();

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 2))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.False(
            Assert.Single(result.Events.OfType<CombatAttackEvent>()).DefenderGone);
    }

    [Fact]
    public void ZapAttackerZapsAdjacentAttackerForTwiceDamageFromMagic()
    {
        // effhndlr.pas:2048-2063 EffZapAttacker, run inside CalcWeaponDamage
        // (cbtacts.pas:280): 'gets zapped' with the effect pause, then
        // InflictNonWeaponDamage(curChar, currentDamage * 2, 0, False) with
        // element mask $08 (fxengine.pas:974-1033: "from Magic" message,
        // ClearMessageWindow). The defender still takes the damage.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 3))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        var attackerId = attacker.Character.Identity.Id;
        var defenderId = defender.Character.Identity.Id;
        Assert.Equal(
            new CombatEvent[]
            {
                new CombatSoundEvent(CombatSoundCue.Hit),
                new CombatCreatureMessageEvent(
                    attackerId,
                    "gets zapped",
                    Pause: true),
                new CombatNonWeaponDamageEvent(attackerId, 6, 0x08),
                new CombatMessageWindowClearedEvent(),
                new CombatAttackEvent(
                    attackerId,
                    defenderId,
                    CombatAttackManner.Normal,
                    Hit: true,
                    ShownDamage: 3),
            },
            result.Events.Skip(2).SkipLast(1));
        Assert.Equal(4, attacker.Character.CurrentHitPoints);
        Assert.Equal(7, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void ZapAttackerReflectsWrappedByteDamage()
    {
        // SOURCE DEFECT: effhndlr.pas:2055 currentDamage * 2 is stored in a
        // Byte, so 200 zaps for 144.
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.MaximumHitPoints = 255;
        attacker.Character.CurrentHitPoints = 255;
        defender.Character.MaximumHitPoints = 255;
        defender.Character.CurrentHitPoints = 255;
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 200))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 200));

        Assert.Contains(
            new CombatNonWeaponDamageEvent(
                attacker.Character.Identity.Id,
                144,
                0x08),
            result.Events);
        Assert.Equal(111, attacker.Character.CurrentHitPoints);
    }

    [Fact]
    public void ProtectionFromNormalMissilesDoesNotAvoidAdjacentAttack()
    {
        // effhndlr.pas:1209 AvoidMissile needs CalcDistance > 1, so a
        // plus-zero weapon striking from an adjacent cell is not avoided
        // and rolls no d100 (SequenceRandom would run out).
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(
            new(KnownEffectIds.ProtectionFromNormalMissiles, 0, 0, 0));
        attacker.SetPrimaryWeapon(new(
            2,
            1,
            8,
            0,
            false,
            6,
            true));

        var result = new CombatAttackCommand(new SequenceRandom(20, 4))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.Equal(0, result.MissilesAvoided);
        Assert.Equal(4, result.DamageApplied);
        Assert.Equal(6, defender.Character.CurrentHitPoints);
        Assert.DoesNotContain(
            result.Events,
            item => item is CombatCreatureMessageEvent);
    }

    [Fact]
    public void ParalyzingStrikeAddsParalysisAfterDamageIsApplied()
    {
        // cbtacts.pas:343-350 inflicts damage before condition 2/3;
        // effhndlr.pas:1833-1836 then calls ParalyzeTarget and clears scratch.
        // ParalyzeTarget (691-698) only adds effect 52: the target's actions
        // end when its turn starts (condition 7), not at once.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        defender.Initiative = 5;
        defender.Movement = 6;
        defender.Guarding = true;
        attacker.Character.AddEffect(new(KnownEffectIds.ParalyzingStrike, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 4, 1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.Equal(4, result.DamageApplied);
        Assert.True(defender.Character.HasEffect(KnownEffectIds.Paralyzed));
        Assert.True(result.TargetParalyzed);
        Assert.Equal(6, defender.Character.CurrentHitPoints);
        Assert.Equal(5, defender.Initiative);
        Assert.Equal(6, defender.Movement);
        Assert.True(defender.Guarding);
    }

    [Fact]
    public void ParalyzingHitAddsParalysisAfterFailedSave()
    {
        // effhndlr.pas:1517-1519 calls ParalyzeTarget for 100 minutes
        // after save type 0 failure.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        attacker.Character.AddEffect(new(KnownEffectIds.ParalyzingHit, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1, 4))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.True(defender.Character.HasEffect(KnownEffectIds.Paralyzed));
        Assert.Equal(100, Assert.Single(
            defender.Character.Effects,
            effect => effect.Id == KnownEffectIds.Paralyzed).Duration);
        Assert.True(result.TargetParalyzed);
    }

    [Fact]
    public void ParalyzeTargetIgnoresEffectNinetySeven()
    {
        // effhndlr.pas:691-698 ParalyzeTarget rolls a type-0 save and calls
        // AddEffect(52): no condition 9 runs, so effect 97 does not stop it.
        var (_, _, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        defender.Character.AddEffect(new(new(EffectKind.ImmuneHold), 0, 1, 0));

        var applied = Paralyzes(defender.Character, new FixedRandom(10));

        Assert.True(applied);
        Assert.True(defender.Character.HasEffect(KnownEffectIds.Paralyzed));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public void ParalyzeSaveUsesTheRobeMoon(byte phase, bool paralyzed)
    {
        // fxengine.pas:601-607: a mage of a robe order saves one lower in moon phase 0.
        var mage = new Character(
            new CharacterIdentity(new(7), "Mage", Race.Human, CharacterClass.Mage, 0, 0)
            {
                RobeOrder = 1,
            },
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        mage.Progression.SetClassLevel(5, 3);
        mage.SavingThrows.Set(0, 10);

        var applied = Paralyzes(mage, new FixedRandom(10), moon: new Krynn.Core.Moons.FuncRobeMoonSource(_ => phase));

        Assert.Equal(paralyzed, applied);
    }

    [Fact]
    public void EffectNinetyNineSavesParalysisThroughTheSaveRoll()
    {
        // effhndlr.pas:1946-1951: condition 12 sets a type-0 save roll to
        // 100, so the save in ParalyzeTarget (effhndlr.pas:693) passes.
        var (_, _, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        defender.Character.AddEffect(new(new(EffectKind.ImmunePoisonHold), 0, 1, 0));

        var applied = Paralyzes(defender.Character, new FixedRandom(10));

        Assert.False(applied);
        Assert.False(defender.Character.HasEffect(KnownEffectIds.Paralyzed));
    }

    [Theory]
    [InlineData(8, 2, true)]
    [InlineData(45, 2, true)]
    [InlineData(9, 0, true)]
    [InlineData(46, 0, true)]
    [InlineData(8, 0, false)]
    [InlineData(9, 2, false)]
    public void ParalysisSaveSeesAttackerAlignmentForProtectionEffects(
        byte protectionId,
        byte attackerAlignment,
        bool saved)
    {
        // effhndlr.pas:688-698 ParalyzeTarget rolls RollSavingThrow(target,
        // 0, 0) while curChar is the attacker, and EffProtEvil/EffProtGood
        // (effhndlr.pas:809-825) add 2 against that alignment.
        var (_, _, defender) = CreateEncounter();
        var attacker = new Character(
            new CharacterIdentity(
                new(99),
                "Attacker",
                Race.Human,
                CharacterClass.Fighter,
                0,
                unchecked((sbyte)attackerAlignment)),
            new(),
            new());
        defender.Character.SavingThrows.Set(0, 12);
        defender.Character.AddEffect(new(EffectId.FromChampions(protectionId), 0, 1, 0));

        var applied = Paralyzes(defender.Character, new FixedRandom(10), attacker);

        Assert.Equal(!saved, applied);
    }

    [Fact]
    public void GhoulTouchParalyzesEligibleRaceAfterFailedSave()
    {
        // effhndlr.pas:1880-1884 applies effect 52 for 100 minutes
        // to races greater than Qualinesti Elf after save type 0 fails.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        attacker.Character.AddEffect(new(KnownEffectIds.GhoulParalysis, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1, 4))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.True(defender.Character.HasEffect(KnownEffectIds.Paralyzed));
        Assert.True(result.TargetParalyzed);
    }

    [Fact]
    public void StrongPoisonAttackAddsPoisonedAfterFailedSave()
    {
        // effhndlr.pas:1870-1872 and 1430-1437 delegate PoisonTarget
        // with -2/+4 modifiers; a natural 1 saving throw fails.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        attacker.Character.AddEffect(new(KnownEffectIds.StrongPoisonAttack, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1, 4))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.True(defender.Character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Fact]
    public void DisruptionSetsLeveledUndeadGoneAndRunsHpZeroCleanup()
    {
        // effhndlr.pas:2086-2093 sets leveled undead Gone.
        // fxengine.pas:245-261 runs HP-zero removal callbacks.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Identity.SetCharacterType(0x02);
        defender.Character.Runtime.LevelUndead = 2;
        // A helpless defender would be slain instead (cbtacts.pas
        // RollAttacks), so Silence stands for the HP-zero effects.
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.Disruption, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.False(result.Hit);
        Assert.Equal(CreatureStatus.Gone, defender.Character.Status);
        Assert.False(defender.Character.InPlay);
        Assert.False(defender.Character.HasEffect(KnownEffectIds.Silence));
    }

    [Fact]
    public void SetAttackDamageDrawsOnTheAttackRollAndReplacesMeleeDamage()
    {
        // effhndlr.pas:784-806 EffSetAttackDamage runs from condition 10
        // (fxengine.pas:571, 419) and condition 4 (cbtacts.pas:279,
        // fxengine.pas:388). Draws: d20 20, the condition-10 d6 (6, its
        // damage unused), the weapon's 1d4 (4), the condition-4 d6 (3).
        // Adjacent, damage is 3 + Strength 0 + 2 + the readied weapon's
        // plus 2 (equipped[0]^.plus, line 792), not its damage modifier;
        // thac0Adj is thac0Base + Strength to-hit 0.
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4, DamageModifier: 5, Plus: 2));
        attacker.Character.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 6, 4, 3))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 4));

        Assert.True(result.Hit);
        Assert.Equal(7, result.DamageRolled);
        Assert.Equal(3, defender.Character.CurrentHitPoints);
        Assert.Equal((byte)40, attacker.Character.Runtime.AdjustedThac0);
    }

    [Fact]
    public void SetAttackDamageThac0StaysSetAndDropsTheWeaponBonus()
    {
        // effhndlr.pas:795-801 resets thac0Adj to thac0Base plus the
        // Strength to-hit adjustment before the hit test (fxengine.pas:
        // 571, 584), dropping the +3 a recalculation added
        // (charhlp.pas:369). A d20 of 8 needs thac0Adj 42 against AC 10:
        // 43 would hit, 40 misses. thac0Adj keeps the value afterward.
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Runtime.AdjustedThac0 = 43;
        attacker.Character.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(8, 6))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 4));

        Assert.False(result.Hit);
        Assert.Equal((byte)40, attacker.Character.Runtime.AdjustedThac0);
    }

    [Fact]
    public void SetAttackDamageDoesNotRunOnANaturalOne()
    {
        // fxengine.pas:569: condition 10 runs only for a d20 above 1, so a
        // natural 1 draws no die and leaves thac0Adj alone.
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Runtime.AdjustedThac0 = 43;
        attacker.Character.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(1))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 4));

        Assert.False(result.Hit);
        Assert.Equal((byte)43, attacker.Character.Runtime.AdjustedThac0);
    }

    [Fact]
    public void DragonSlayerDrawsOnTheAttackRollAndReplacesDamage()
    {
        // effhndlr.pas:1637-1643 EffDragonSlayer runs last in condition 10
        // (fxengine.pas:419-421): against targetFlags $01 it adds 2 to
        // gAttackRoll and draws a d12 whose damage CalcWeaponDamage
        // overwrites. A d20 of 8 + thac0Adj 40 needs 50 against AC 10, so
        // only the +2 makes it hit. Condition 4 (line 388) draws again
        // after the weapon's 1d4: 5 * 3 + 4 + Strength 16's 1 = 20.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.MaximumHitPoints = 50;
        defender.Character.CurrentHitPoints = 50;
        defender.Character.Runtime.TargetFlags = 0x01;
        attacker.Character.Progression.UsesStrength = true;
        attacker.Character.Abilities[Ability.Strength] = new(16, 16);
        attacker.Character.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(8, 1, 4, 5))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 4));

        Assert.True(result.Hit);
        Assert.Equal(20, result.DamageRolled);
        Assert.Equal(30, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void DragonSlayerDrawsNothingAgainstANonDragon()
    {
        // effhndlr.pas:1640: without targetFlags bit $01 the handler rolls
        // nothing, so only the d20 and the weapon's 1d4 are drawn.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Runtime.TargetFlags = 0xfe;
        attacker.Character.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 4))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 4));

        Assert.Equal(4, result.DamageRolled);
    }

    [Fact]
    public void SetAttackDamageDieComesBeforeDragonSlayers()
    {
        // fxengine.pas:419-421: in condition 10 effect 7's d6 (6) comes
        // first and effect 75's d12 (1) last. fxengine.pas:388: after the
        // weapon's 1d4 (4), condition 4 draws effect 7's d6 (2) before
        // effect 75's d12 (5), whose 5 * 3 + 4 + Strength 0 = 19 replaces
        // effect 7's damage.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.MaximumHitPoints = 50;
        defender.Character.CurrentHitPoints = 50;
        defender.Character.Runtime.TargetFlags = 0x01;
        attacker.Character.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 6, 1, 4, 2, 5))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 4));

        Assert.Equal(19, result.DamageRolled);
    }

    [Fact]
    public void DragonSlayerDoesNotDrawOnANaturalOne()
    {
        // fxengine.pas:569: condition 10 runs only for a d20 above 1.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Runtime.TargetFlags = 0x01;
        attacker.Character.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(1))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 4));

        Assert.False(result.Hit);
    }

    [Fact]
    public void DisruptionKillStillRunsTheDefendersZapAttacker()
    {
        // effhndlr.pas:2086-2093 kills from condition 4 (cbtacts.pas:279);
        // CalcWeaponDamage still runs the defender's condition 5 (line 280).
        // Zap Attacker (112) is not in hpZeroEffectIds (gdconsts.pas:311),
        // so it zaps the adjacent attacker for currentDamage * 2
        // (effhndlr.pas:2048-2063). RollAttacks skips ProcessAttackResult
        // (cbtacts.pas:840): no attack line.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Identity.SetCharacterType(0x02);
        defender.Character.Runtime.LevelUndead = 2;
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.Disruption, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 3))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        var attackerId = attacker.Character.Identity.Id;
        var defenderId = defender.Character.Identity.Id;
        Assert.Equal(
            new CombatEvent[]
            {
                new CombatSoundEvent(CombatSoundCue.Hit),
                new CombatCreatureMessageEvent(defenderId, "is disrupted"),
                new CombatCreatureDownedEvent(defenderId),
                new CombatPauseEvent(),
                new CombatMessageWindowClearedEvent(),
                new CombatCreatureMessageEvent(
                    attackerId,
                    "gets zapped",
                    Pause: true),
                new CombatNonWeaponDamageEvent(attackerId, 6, 0x08),
                new CombatMessageWindowClearedEvent(),
            },
            result.Events.SkipWhile(e => e is not CombatSoundEvent)
                .Take(8));
        Assert.DoesNotContain(result.Events, e => e is CombatAttackEvent);
        Assert.Equal(CreatureStatus.Gone, defender.Character.Status);
        Assert.Equal(4, attacker.Character.CurrentHitPoints);
    }

    [Fact]
    public void OpportunityAttackDisruptsLeveledUndeadWithoutAMissLine()
    {
        // cbtacts.pas:520 MakeAttack sets the target (line 913), so
        // EffDisruption (effhndlr.pas:2086-2093) reads the defender and
        // kills it Gone. The hit sets anyHit (line 837): no miss line.
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        defender.Character.Identity.SetCharacterType(0x02);
        defender.Character.Runtime.LevelUndead = 2;
        attacker.Character.AddEffect(new(KnownEffectIds.Disruption, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.Equal(CreatureStatus.Gone, defender.Character.Status);
        Assert.False(defender.IsInPlay);
        Assert.Equal(0, defender.Character.CurrentHitPoints);
        Assert.Contains(
            new CombatCreatureMessageEvent(
                defender.Character.Identity.Id,
                "is disrupted"),
            result.Events);
        Assert.DoesNotContain(result.Events, e => e is CombatAttackEvent);
        Assert.DoesNotContain(
            result.Events,
            e => e is CombatSoundEvent { Cue: CombatSoundCue.Miss });
    }

    [Fact]
    public void PoisonKillRunsHitPointZeroCleanup()
    {
        // effhndlr.pas:1412-1427 poisons and kills the target after a failed
        // type-0 save; fxengine.pas:245-261 runs HP-zero effect cleanup.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        // A helpless defender would be slain instead (cbtacts.pas
        // RollAttacks), so Silence stands for the HP-zero effects.
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.PoisonAttack, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1, 1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.Equal(CreatureStatus.Dead, defender.Character.Status);
        Assert.False(defender.Character.InPlay);
        Assert.Equal(0, defender.Character.CurrentHitPoints);
        Assert.False(defender.Character.HasEffect(KnownEffectIds.Silence));
    }

    [Fact]
    public void PoisonResistanceStrengthAddsToPositivePoisonSaveModifier()
    {
        // effhndlr.pas:1412-1429 adds Poison Resistance strength
        // to positive save modifiers; negative modifiers become zero.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        defender.Character.AddEffect(new(
            KnownEffectIds.PoisonResistance,
            0,
            10,
            0));
        attacker.Character.AddEffect(new(
            KnownEffectIds.WeakPoisonAttack,
            0,
            1,
            0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1, 1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.True(defender.Character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Theory]
    [InlineData(86, 11, true)]
    [InlineData(86, 12, false)]
    [InlineData(87, 9, false)]
    [InlineData(87, 8, true)]
    public void PoisonAttackEffectIdsUseTheirSourceSaveModifiers(
        byte effectId,
        int saveRoll,
        bool poisoned)
    {
        // effhndlr.pas:2203-2204: effect 86 is EffStrongPoisonAttack,
        // PoisonTarget(-2) (lines 1870-1873); effect 87 is
        // EffSlightPoisonAttack, PoisonTarget(+1) (lines 1875-1878). A save
        // of 10 then needs 12 against 86 and 9 against 87.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 10);
        attacker.Character.AddEffect(new(EffectId.FromChampions(effectId), 0, 1, 0));

        new CombatAttackCommand(new SequenceRandom(20, 1, saveRoll))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.Equal(
            poisoned,
            defender.Character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Fact]
    public void PoisonHitKillsTargetAlreadyPoisonedUnderSlowPoison()
    {
        // effhndlr.pas:1412-1428 PoisonTarget does not check for effect 55:
        // a target kept alive by Slow Poison (effect 22) still rolls and,
        // on a failed save, is killed.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        defender.Character.AddEffect(new(KnownEffectIds.Poisoned, 0, 255, 0));
        defender.Character.AddEffect(new(KnownEffectIds.SlowPoison, 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.PoisonAttack, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1, 1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.Equal(CreatureStatus.Dead, defender.Character.Status);
        Assert.False(defender.Character.InPlay);
    }

    [Fact]
    public void PoisonHitAddsZeroDurationStrength255Poison()
    {
        // effhndlr.pas:1427 AddEffect(other, POISONED, 0, 255, False).
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 20);
        attacker.Character.AddEffect(new(KnownEffectIds.PoisonAttack, 0, 1, 0));

        new CombatAttackCommand(new SequenceRandom(20, 1, 1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        var poisoned = Assert.Single(
            defender.Character.Effects,
            effect => effect.Id == KnownEffectIds.Poisoned);
        Assert.Equal(255, poisoned.Strength);
        Assert.Equal(0, poisoned.Duration);
        Assert.Equal(0, poisoned.OnRemove);
    }

    [Fact]
    public void PoisonResistanceStrengthWrapsShortIntSaveModifier()
    {
        // effhndlr.pas:1423: Inc(saveMod, strength) on a ShortInt wraps
        // (SOURCE DEFECT), so 4 + 250 = 254 is -2. fxengine.pas:607 adds it
        // to the Byte saveRoll: 11 - 2 = 9 fails a save of 10.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 10);
        defender.Character.AddEffect(new(
            KnownEffectIds.PoisonResistance,
            0,
            250,
            0));
        attacker.Character.AddEffect(new(
            KnownEffectIds.WeakPoisonAttack,
            0,
            1,
            0));

        new CombatAttackCommand(new SequenceRandom(20, 1, 11))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(defender.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.Equal(CreatureStatus.Dead, defender.Character.Status);
    }

    [Fact]
    public void PoisonHitSaveCountsTheAttackerAsOpposingCreature()
    {
        // effhndlr.pas:1424 RollSavingThrow reads curChar, which MakeAttack
        // sets to the attacker (cbtacts.pas:922-923). Effect 9 gives +2
        // against an alignment-0 opponent, so 10 + 2 makes a save of 12.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.SavingThrows.Set(0, 12);
        defender.Character.AddEffect(new(new EffectId(EffectKind.ProtectionFromGood), 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.PoisonAttack, 0, 1, 0));

        new CombatAttackCommand(new SequenceRandom(20, 1, 10))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.False(defender.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.True(defender.Character.InPlay);
    }

    [Fact]
    public void DisarmAttackerRemovesUncursedReadiedWeaponWhenHitGoesDown()
    {
        // cbtacts.pas:350-356 calls condition 13 after the defender goes
        // down; effhndlr.pas:1470-1500 then disarms an uncursed melee weapon.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;
        defender.Character.AddEffect(new(KnownEffectIds.DisarmAttacker, 0, 1, 0));
        attacker.Character.Abilities[Ability.Dexterity] = new(3, 3);
        attacker.Character.AddItem(new(
            new(1),
            "Sword",
            new(3),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });
        attacker.SetPrimaryWeapon(new(2, 1, 8));

        var result = new CombatAttackCommand(new FixedRandom(20))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.True(result.WeaponDisarmed);
        Assert.Equal(new ItemId(1), result.DisarmedItemId);
        Assert.Empty(attacker.Character.Inventory);
        // User override (2026-12-21): the Baaz turns to stone, then the
        // weapon sticks, replacing effhndlr.pas:1479's 'loses his weapon'.
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    defender.Character.Identity.Id,
                    "is turned to stone",
                    Pause: true),
                new CombatCreatureMessageEvent(
                    attacker.Character.Identity.Id,
                    "weapon is stuck in the stone",
                    Pause: true),
            ],
            result.Events.OfType<CombatCreatureMessageEvent>());
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void DisarmAttackerHonorsCursedHammerAndQueuedSpellExclusions(
        bool cursed,
        bool spiritualHammer,
        bool queuedSpell)
    {
        // effhndlr.pas:1470-1500 rejects cursed and Spiritual Hammer items
        // and any attack with a queued/current spell.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;
        defender.Character.AddEffect(new(KnownEffectIds.DisarmAttacker, 0, 1, 0));
        attacker.Character.Abilities[Ability.Dexterity] = new(3, 3);
        if (queuedSpell)
        {
            attacker.QueuedSpell = new(SpellKind.BlessCleric);
        }

        var item = new Item(
            new(1),
            spiritualHammer ? "Spiritual Hammer" : "Sword",
            spiritualHammer
                ? KnownItemTypes.SpiritualHammer
                : new(3),
            new StandardItemData(
                0,
                spiritualHammer
                    ? KnownEffectIds.SpiritualHammer.ChampionsNumber
                    : (byte)0,
                (byte)(spiritualHammer ? 0x80 : 0)),
            thirdNameId: (byte)(spiritualHammer ? 121 : 0))
        {
            Cursed = cursed,
            Plus = 1,
            Equipped = true,
        };
        attacker.Character.AddItem(item);
        attacker.SetPrimaryWeapon(new(2, 1, 8));

        var result = new CombatAttackCommand(new FixedRandom(20))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.True(result.Hit);
        Assert.False(result.WeaponDisarmed);
        Assert.Contains(item, attacker.Character.Inventory);
        Assert.True(item.Equipped);
    }

    [Fact]
    public void DisplacedEffectMissesFirstAttackAndSetsMark()
    {
        // effhndlr.pas:1887-1893 first -1/mark $10 attack; later marked call no-op.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(new(KnownEffectIds.Displaced, 0, 0, 0));
        attacker.Character.Progression = new()
        {
            BaseThac0 = 45,
            MovementBase = 12,
        };
        defender.Character.Progression = new()
        {
            BaseArmorClass = 10,
            MovementBase = 12,
        };

        var result = new CombatAttackCommand(new FixedRandom(5))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.False(result.Hit);
        Assert.Equal(0x10, Assert.Single(
            defender.Character.Effects,
            effect => effect.Id == KnownEffectIds.Displaced).Strength);
    }

    [Fact]
    public void DisplacedEffectOverridesNaturalTwentyAfterSourceConversion()
    {
        // fxengine.pas:568-574 converts natural 20 to 100 before condition 16;
        // effhndlr.pas:1891-1893 then replaces the first attack roll with -1.
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(new(
            KnownEffectIds.Displaced,
            0,
            0,
            0));

        var result = new CombatAttackCommand(new FixedRandom(20))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8));

        Assert.False(result.Hit);
        Assert.Equal(-1, result.AttackRoll);
        Assert.Equal(0x10, Assert.Single(
            defender.Character.Effects,
            effect => effect.Id == KnownEffectIds.Displaced).Strength);
    }

    [Fact]
    public void WeaponProfileDoesNotRollDamageAfterMiss()
    {
        var (session, attacker, defender) = CreateEncounter();
        var random = new SequenceRandom(1);

        var result = new CombatAttackCommand(random).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(1, 1, 8));

        Assert.Equal(0, result.DamageRolled);
        Assert.Equal(0, result.Hits);
    }

    [Fact]
    public void AttackProfileCannotExceedAttacksRemainingInPhase()
    {
        var (session, attacker, defender) = CreateEncounter();
        var random = new SequenceRandom(20, 1);

        var result = new CombatAttackCommand(random).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(3, 1, 8));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.Equal(0, attacker.GetAttacksRemaining(1));
    }

    [Fact]
    public void EquippedItemSelectsConfiguredWeaponProfile()
    {
        var (session, attacker, defender) = CreateEncounter();
        var weapon = new Item(
            new(1),
            "Synthetic sword",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        };
        attacker.Character.AddItem(weapon);
        var catalog = new CombatWeaponCatalog(
            [new(KnownItemTypes.Hoopak, new(
                4,
                1,
                8,
                1,
                Range: 6,
                Ranged: true,
                Throwable: true))],
            new(2, 1, 2));
        session.End();
        session.Start();
        session.ConfigurePrimaryWeapon(attacker.Character.Identity.Id, catalog);
        session.BeginRound();

        var result = new CombatAttackCommand(new SequenceRandom(20, 4, 20, 4))
            .ExecuteEquipped(session, attacker, defender);

        Assert.Equal(2, result.AttacksAttempted);
        Assert.Equal(10, result.DamageRolled);
    }

    [Fact]
    public void MissingEquippedProfileUsesUnarmedFallback()
    {
        var (session, attacker, _) = CreateEncounter();
        var catalog = new CombatWeaponCatalog(
            [new(KnownItemTypes.Hoopak, new(3, 1, 8))],
            new(1, 1, 3, 0));
        attacker.Character.Runtime.Attacks = 5;
        session.ConfigurePrimaryWeapon(attacker.Character.Identity.Id, catalog);

        Assert.Equal(5, attacker.PrimaryHalfAttackRate);
        Assert.Equal(3, attacker.PrimaryWeapon!.DamageSides);
    }

    [Fact]
    public void ExplicitRearAttackUsesRearArmorClass()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Progression = new()
        {
            BaseThac0 = 45,
            BaseArmorClass = 10,
            MovementBase = 12,
        };
        defender.Character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = 12,
            MovementBase = 12,
        };
        defender.RearArmorClass = 7;
        defender.Facing = GridDirection.NorthWest;

        var rear = new CombatAttackCommand(new FixedRandom(8)).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(1, 1, 2),
            fromBehind: true);

        Assert.True(rear.Hit);
        Assert.Equal(GridDirection.NorthWest, defender.Facing);
    }

    [Fact]
    public void ZeroAdjustedThac0IsUsedInsteadOfFallingBackToBase()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Progression = new()
        {
            BaseThac0 = 40,
            BaseArmorClass = 10,
            MovementBase = 12,
        };
        attacker.Character.Runtime.AdjustedThac0 = 0;
        defender.Character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = 30,
            MovementBase = 12,
        };

        var result = new CombatAttackCommand(new FixedRandom(10))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 4));

        Assert.False(result.Hit);
    }

    [Fact]
    public void EligibleThiefBackstabUsesRearArmorAndMultipliesDamage()
    {
        var (session, attacker, defender) = CreateEncounter();
        var progression = new CharacterProgression
        {
            BaseThac0 = 40,
            BaseArmorClass = 7,
            MovementBase = 12,
        };
        progression.SetClassLevel(6, 1);
        attacker.Character.Progression = progression;
        defender.Character.Progression = new()
        {
            BaseThac0 = 40,
            BaseArmorClass = 7,
            MovementBase = 12,
        };
        defender.RearArmorClass = 15;
        defender.AttacksTaken = 2;
        defender.Facing = GridDirection.East;
        attacker.SetPrimaryWeapon(new(2, 1, 4, 0, true));

        var result = new CombatAttackCommand(new SequenceRandom(9, 3))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 4));

        Assert.True(result.Backstab);
        Assert.Equal(6, result.DamageRolled);
        Assert.Equal(3, defender.AttacksTaken);
        Assert.Equal(GridDirection.East, defender.Facing);
    }

    [Fact]
    public void BackstabMultipliesAfterDefenderHalvesDamage()
    {
        // cbtacts.pas:280-285 CalcWeaponDamage: the defender's condition-5
        // effects (EffHalfSlashPierce halves a no-flag weapon,
        // effhndlr.pas:1956-1960) run before the backstab multiplier. A 3 is halved
        // to 1 then doubled to 2; multiplying first would give 6 div 2 = 3.
        var (session, attacker, defender) = CreateBackstabEncounter();
        defender.Character.AddEffect(new(KnownEffectIds.HalfSlashPierce, 0, 0, 0));

        var result = new CombatAttackCommand(new SequenceRandom(9, 3))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 4));

        Assert.True(result.Backstab);
        Assert.Equal(6, result.DamageRolled);
        Assert.Equal(2, result.DamageApplied);
        Assert.Equal(8, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void ZapAttackerReflectsDamageBeforeBackstabMultiplier()
    {
        // effhndlr.pas:2054-2059 EffZapAttacker doubles the pending damage,
        // which cbtacts.pas:281-285 multiplies for the backstab only
        // afterwards: a 3 zaps for 6, while the defender takes 3 * 2 = 6.
        var (session, attacker, defender) = CreateBackstabEncounter();
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));

        var result = new CombatAttackCommand(new SequenceRandom(9, 3))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 4));

        Assert.True(result.Backstab);
        Assert.Contains(
            new CombatNonWeaponDamageEvent(
                attacker.Character.Identity.Id,
                6,
                0x08),
            result.Events);
        Assert.Equal(4, attacker.Character.CurrentHitPoints);
        Assert.Equal(4, defender.Character.CurrentHitPoints);
    }

    [Theory]
    [InlineData(0, GridDirection.West)]
    [InlineData(1, GridDirection.North)]
    public void GuardAttackCountsOnAMissAndOnlyTheFirstTurnsTheDefender(
        byte earlierAttacks,
        GridDirection expected)
    {
        // cbtacts.pas:385-386, 900-913; cbtmap.pas:426.
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        defender.AttacksTaken = earlierAttacks;
        defender.Facing = GridDirection.North;

        _ = new CombatAttackCommand(new SequenceRandom(1))
            .ExecuteGuard(session, attacker, defender);

        Assert.Equal(earlierAttacks + 1, defender.AttacksTaken);
        Assert.Equal(expected, defender.Facing);
        Assert.Equal(GridDirection.East, attacker.Facing);
    }

    [Fact]
    public void OpportunityAttackNeitherCountsNorTurnsTheDefender()
    {
        // cbtacts.pas:520: fromBehind 1 and no NoteAttackDirection.
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        defender.Facing = GridDirection.North;

        _ = new CombatAttackCommand(new SequenceRandom(20, 1))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.Equal(0, defender.AttacksTaken);
        Assert.Equal(GridDirection.North, defender.Facing);
        Assert.Equal(GridDirection.East, attacker.Facing);
    }

    [Fact]
    public void UnarmedProfileIsBackstabCapable()
    {
        // cbtacts.pas:1335: weapon = nil.
        var (_, attacker, _) = CreateEncounter();
        var catalog = new CombatWeaponCatalog(
            new Dictionary<ItemTypeId, CombatWeaponProfile>(),
            new(2, 1, 2));

        Assert.True(catalog.Resolve(attacker.Character).BackstabCapable);
    }

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender)
        CreateBackstabEncounter()
    {
        // The setup of EligibleThiefBackstabUsesRearArmorAndMultipliesDamage:
        // a level-1 thief, multiplier (1 - 1) div 4 + 2 = 2.
        var (session, attacker, defender) = CreateEncounter();
        var progression = new CharacterProgression
        {
            BaseThac0 = 40,
            BaseArmorClass = 7,
            MovementBase = 12,
        };
        progression.SetClassLevel(6, 1);
        attacker.Character.Progression = progression;
        defender.Character.Progression = new()
        {
            BaseThac0 = 40,
            BaseArmorClass = 7,
            MovementBase = 12,
        };
        defender.RearArmorClass = 15;
        defender.AttacksTaken = 2;
        defender.Facing = GridDirection.East;
        attacker.SetPrimaryWeapon(new(2, 1, 4, 0, true));
        return (session, attacker, defender);
    }

    [Fact]
    public void LargeTargetUsesConfiguredLargeWeaponDamage()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Appearance =
            new CharacterAppearance
            {
                IconDimensions = 2,
            };
        attacker.SetPrimaryWeapon(new(
            2,
            1,
            4,
            0,
            false,
            0,
            false,
            false,
            2,
            8,
            2));

        var result = new CombatAttackCommand(new SequenceRandom(20, 3, 3))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 4));

        Assert.True(result.Hit);
        Assert.Equal(8, result.DamageRolled);
    }

    // cbtacts.pas:384-386, 913: GuardersAttack does not restore the target.
    [Fact]
    public void GuardAttackKeepsTheMoverAsTarget()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Target = CombatSessionTestCreatures.Absent(99);
        attacker.Guarding = true;
        attacker.SetPrimaryWeapon(new(2, 1, 4));

        _ = new CombatAttackCommand(new SequenceRandom(1))
            .ExecuteGuard(session, attacker, defender);

        Assert.Same(defender, attacker.Target);
        Assert.False(attacker.Guarding);
    }

    // cbtacts.pas:370-389: unlike AttacksOfOpportunity (line 499),
    // GuardersAttack does not ask CanTarget.
    [Fact]
    public void GuardAttackStrikesACreatureThatCannotBeTargeted()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        defender.Character.AddEffect(new(KnownEffectIds.Invisibility, 0, 0, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 3))
            .ExecuteGuard(session, attacker, defender);

        Assert.True(result.Hit);
    }

    // cbtacts.pas:852-856, 870-872: an attacker that goes down loses the
    // attacks left in that form, and its actions end.
    [Fact]
    public void AttackerDownedByItsOwnHitStopsAttacking()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.AttacksLeft1 = 3;
        attacker.AttacksLeft2 = 0;
        attacker.Character.CurrentHitPoints = 2;
        defender.Character.AddEffect(new(KnownEffectIds.ZapAttacker, 0, 0, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 3))
            .Execute(session, attacker, defender, new CombatAttackProfile(3, 1, 8));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.False(attacker.IsInPlay);
        Assert.Equal(0, attacker.AttacksLeft1);
        Assert.Equal(7, defender.Character.CurrentHitPoints);
    }

    // fxengine.pas:573-585: the zone's modifier for the attacker's side.
    [Theory]
    [InlineData(CombatSide.Player, true)]
    [InlineData(CombatSide.Enemy, false)]
    public void ZoneThac0ModifierAppliesToItsSide(CombatSide side, bool hits)
    {
        var attacker = CreateCombatant(1, new(1, 1), side);
        var defender = CreateCombatant(
            2,
            new(2, 1),
            side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player);
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        var session = new CombatSession([attacker, defender], new FixedRandom(1))
        {
            ZoneThac0 = ZoneThac0Modifiers.FromWords(100, 0xFF9C),
        };

        var result = new CombatAttackCommand(new SequenceRandom(10, 3))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.Equal(hits, result.Hit);
    }

    [Fact]
    public void OpportunityAttackIsFreeAndRestoresPreviousTarget()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Target = CombatSessionTestCreatures.Absent(99);
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        var command = new CombatAttackCommand(new SequenceRandom(20, 3));

        var result = command.ExecuteOpportunity(session, attacker, defender);

        Assert.True(result.Hit);
        Assert.Equal(new CharacterId(99), attacker.TargetId);
        Assert.False(attacker.Guarding);
    }

    [Fact]
    public void OpportunityAttackConsumesRemainingAttacksFromSelectedAndLowerPhases()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 1;
        // cbtacts.pas:274-276: the phase-2 swing rolls curRolls/curDice/
        // curMod[2] (runtime index 1), here the weapon's 1d4.
        attacker.Character.Runtime.SetCurrentProfile(1, 0, 1, 4, 0);

        // cbtacts.pas:437-528 selects the phase; 773-872 consumes it and
        // lower phases, then ends actions when no attacks remain.
        var result = new CombatAttackCommand(
            new SequenceRandom(20, 1, 20, 2))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.Equal(2, result.AttacksAttempted);
        Assert.Equal(2, result.Hits);
        Assert.Equal(3, result.DamageRolled);
        Assert.Equal(0, attacker.GetAttacksRemaining(1));
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
        Assert.Equal(1, attacker.AttackForm);
        Assert.True(attacker.Attacked);
        Assert.Equal(0, attacker.Initiative);
        Assert.Equal(0, attacker.Movement);
    }

    [Fact]
    public void OpportunityAttackRollsTheSecondDamageProfileInPhaseTwo()
    {
        // cbtacts.pas:846 runs CalcWeaponDamage(att, def, phase), which
        // rolls curRolls/curDice/curMod[phase] (lines 274-276): 2d6 + 1 for
        // the phase-2 swing, then the weapon's 1d4 in phase 1.
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 1;
        attacker.Character.Runtime.SetCurrentProfile(1, 0, 2, 6, 1);
        defender.Character.CurrentHitPoints = 50;

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 6, 5, 20, 2))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.Equal(2, result.Hits);
        Assert.Equal(14, result.DamageRolled);
        Assert.Equal(36, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void OpportunityAttackDamageIsNeverBelowZero()
    {
        // Decided by the user 2026-12-25: 1d2 rolling 1, - 3, is 0 damage, before
        // EffEnfeeble (effhndlr.pas:1016-1018). The source's Byte wraps to 254
        // (cbtacts.pas:274-279).
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 2, DamageModifier: -3));
        attacker.Character.AddEffect(new(KnownEffectIds.Enfeebled, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.True(result.Hit);
        Assert.Equal(0, result.DamageRolled);
    }

    [Fact]
    public void OpportunityAttackStopsWhenTheDefenderLeavesPlay()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 1;
        // cbtacts.pas:274-276: the phase-2 swing rolls curRolls/curDice/
        // curMod[2] (runtime index 1), here the weapon's 1d4.
        attacker.Character.Runtime.SetCurrentProfile(1, 0, 1, 4, 0);
        defender.Character.CurrentHitPoints = 1;

        var result = new CombatAttackCommand(new SequenceRandom(20, 1))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.Equal(1, result.AttacksAttempted);
        Assert.False(defender.IsInPlay);
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
        Assert.Equal(1, attacker.GetAttacksRemaining(1));
    }

    [Fact]
    public void DowningCharacterRemovesHitPointZeroEffects()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.AddEffect(new(new(EffectKind.Charm), 0, 1, 0));
        defender.Character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        defender.Character.CurrentHitPoints = 1;

        var result = Execute(session, attacker, defender, 1, 20);

        Assert.Equal(new[] { new EffectId(EffectKind.Charm) }, result.EffectsRemoved);
        Assert.False(defender.Character.HasEffect(new(EffectKind.Charm)));
        Assert.True(defender.Character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Fact]
    public void DowningCharacterRunsCharmRemovalHandler()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Identity.SetNpc(0xB3);
        defender.Character.Runtime.QuickFight = 1;
        defender.Character.AddEffect(new(KnownEffectIds.Charm, 0, 64, 1));
        defender.Character.CurrentHitPoints = 1;

        Execute(session, attacker, defender, 1, 20);

        Assert.Equal(1, defender.Character.Runtime.Hostile);
        Assert.Equal(0, defender.Character.Identity.Npc);
        Assert.Equal(0, defender.Character.Runtime.QuickFight);
    }

    // fxengine.pas:569-585 AttackRoll: only the natural d20 is tested for
    // 1. Natural 5 less 4 (effect 47 against a giant-type attacker,
    // condition 16) leaves gAttackRoll 1, which is not negative, so
    // 1 + THAC0 40 >= 60 - AC 20 hits.
    [Fact]
    public void AdjustedRollOfOneStillHits()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Identity.CharacterType = 0x04;
        defender.Character.Progression = new()
        {
            BaseArmorClass = 20,
        };
        defender.Character.AddEffect(new(
            KnownEffectIds.DwarfGiantDefense,
            0,
            0,
            0));

        var result = Execute(session, attacker, defender, 4, 5);

        Assert.True(result.Hit);
    }

    // cbtacts.pas:817 runs the defender's condition 11 before AttackRoll
    // draws a fresh gAttackRoll (fxengine.pas:568), so protection from
    // evil's -2 (effhndlr.pas:809-816) never reaches the hit test:
    // 10 + 40 >= 60 - 10 hits against an evil attacker.
    [Fact]
    public void ProtectionFromEvilDoesNotPenaliseAWeaponRoll()
    {
        var attacker = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            alignment: 2);
        attacker.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var defender = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession(
            [attacker, defender],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        defender.Character.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 0, 0));

        var result = Execute(session, attacker, defender, 4, 10);

        Assert.True(result.Hit);
    }

    private static CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage,
        int roll) =>
        new CombatAttackCommand(new FixedRandom(roll)).Execute(
            session,
            attacker,
            defender,
            damage);

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender)
        CreateEncounter()
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        attacker.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var defender = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession(
            [attacker, defender],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        return (session, attacker, defender);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        sbyte alignment = 0) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    alignment),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new()
                {
                    BaseThac0 = 40,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    // effhndlr.pas:691-698 ParalyzeTarget with the attacker as curChar.
    private static bool Paralyzes(
        Character target,
        IRandom random,
        Character? attacker = null,
        Krynn.Core.Moons.IRobeMoonSource? moon = null)
    {
        var wielder = new CombatantState(
            attacker ?? new Character(
                new CharacterIdentity(new(98), "Wielder", Race.Human, CharacterClass.Fighter, 0, 0), new(), new()),
            CombatSide.Player,
            new(1, 1),
            true);
        var victim = new CombatantState(target, CombatSide.Enemy, new(2, 1), false);
        var session = new CombatSession([wielder, victim], random, robeMoon: moon);
        wielder.Target = victim;
        session.Effects.State.CurrentCreature = wielder;
        session.Effects.ParalyzeTarget(wielder, 100);
        return target.HasEffect(KnownEffectIds.Paralyzed);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
    }
}
