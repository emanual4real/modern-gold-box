using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// Event order from cbtacts.pas RollAttacks and ProcessAttackResult
/// (lines 299-362): the hit sound then one attack line per hit, a single
/// miss sound and "and Misses" line only when no swing hit, then "lost a
/// spell", "goes down" and CreatureDowned.
/// </summary>
public sealed class CombatAttackEventTests
{
    private static readonly CharacterId AttackerId = new(1);
    private static readonly CharacterId DefenderId = new(2);

    [Fact]
    public void EachHitPlaysTheHitSoundThenItsAttackLine()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 0);

        var result = new CombatAttackCommand(new SequenceRandom(20, 3, 20, 5))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.Normal, true, 3),
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.Normal, true, 5)),
            Shown(result));
    }

    [Fact]
    public void AllMissesGiveOneMissLine()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 0);

        var result = new CombatAttackCommand(new SequenceRandom(1, 1))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(2, result.AttacksAttempted);
        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Miss),
                Attack(CombatAttackManner.Normal, false, 0)),
            Shown(result));
    }

    [Fact]
    public void AMissAfterAHitPrintsNothing()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 0);

        var result = new CombatAttackCommand(new SequenceRandom(20, 4, 1))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.Normal, true, 4)),
            Shown(result));
    }

    // Lines 316-317 and 333: "(from behind) " precedes both the hit text
    // and "and Misses", so the miss line keeps the manner.
    [Fact]
    public void FromBehindMannerIsKeptOnTheMissLine()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);

        var result = new CombatAttackCommand(new SequenceRandom(1))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 8),
                fromBehind: true);

        Assert.Equal(
            Attack(CombatAttackManner.FromBehind, false, 0),
            Shown(result)[^2]);
    }

    // Lines 347-361 with charhlp.pas InflictDamage: 8 damage on 3 hit
    // points leaves 5 excess (Dying); 13 or more excess is Dead. The loop
    // stops once the defender is down.
    [Theory]
    [InlineData(3, 8, CreatureStatus.Dying)]
    [InlineData(3, 3, CreatureStatus.Unconscious)]
    [InlineData(1, 8, CreatureStatus.Dying)]
    public void KillingHitGoesDownThenCreatureDowned(
        byte hitPoints,
        int damage,
        CreatureStatus status)
    {
        var (session, attacker, defender) = CreateEncounter(hitPoints);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 0);

        var result = new CombatAttackCommand(new SequenceRandom(20, damage))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.Normal, true, (byte)damage),
                new CombatGoesDownEvent(DefenderId, status),
                new CombatCreatureDownedEvent(DefenderId)),
            Shown(result));
    }

    [Fact]
    public void OverTenExcessDamageIsKilled()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 1);

        var result = new CombatAttackCommand(new SequenceRandom(20, 12))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 12));

        Assert.Equal(
            new CombatGoesDownEvent(DefenderId, CreatureStatus.Dead),
            Shown(result)[3]);
    }

    // Lines 337-344: damage to a casting defender loses its spell after
    // the attack line.
    [Fact]
    public void CastingDefenderLosesItsSpellAfterTheAttackLine()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        defender.QueuedSpell = new SpellId(SpellKind.BlessCleric);

        var result = new CombatAttackCommand(new SequenceRandom(20, 2))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 8));

        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.Normal, true, 2),
                new CombatSpellLostEvent(DefenderId)),
            Shown(result));
    }

    // RollAttacks helpless branch: no roll, one ProcessAttackResult with
    // manner 3, damage hpCur + 5 and shown damage 1, and both attack
    // phases emptied. 10 + 5 on 10 hit points is 5 excess: Dying.
    [Fact]
    public void HelplessDefenderIsSlainWithOneCruelBlow()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 10);
        defender.Character.AddEffect(new(KnownEffectIds.Helpless, 0, 255, 0));
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);

        var result = new CombatAttackCommand(new SequenceRandom())
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.SlayHelpless, true, 1),
                new CombatGoesDownEvent(DefenderId, CreatureStatus.Dying),
                new CombatCreatureDownedEvent(DefenderId)),
            Shown(result));
        Assert.Equal(0, attacker.GetAttacksRemaining(1));
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
        Assert.Equal(15, result.DamageRolled);
    }

    // SOURCE DEFECT: hpCur + 5 is passed as a Byte, so 251 hit points take
    // (251 + 5) mod 256 = 0 damage and the defender stays up.
    [Fact]
    public void HelplessSlayDamageWrapsAsAByte()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 251);
        defender.Character.AddEffect(new(KnownEffectIds.Helpless, 0, 255, 0));

        var result = new CombatAttackCommand(new SequenceRandom())
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 8));

        Assert.Equal(0, result.DamageRolled);
        Assert.True(defender.IsInPlay);
        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.SlayHelpless, true, 1)),
            Shown(result));
    }

    // effhndlr.pas:2086-2097, viewchar.pas:598-602: unreadying a Mace of
    // Disruption in combat runs EffDisruption with removed True, which
    // ignores the flag and kills an undead current target.
    [Theory]
    [InlineData(0x02, 2, CreatureStatus.Gone, false)]
    [InlineData(0x02, 0, CreatureStatus.Okay, true)]
    [InlineData(0x00, 2, CreatureStatus.Okay, true)]
    public void DisruptionItemRemovalKillsAnUndeadTarget(
        byte characterType,
        sbyte levelUndead,
        CreatureStatus expected,
        bool inPlay)
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        defender.Character.Identity.SetCharacterType(characterType);
        defender.Character.Runtime.LevelUndead = levelUndead;
        attacker.Target = DefenderId;
        var removal = new EffectRemovalResult(
            true,
            new(KnownEffectIds.Disruption, 0, 255, 1),
            true,
            true);

        Assert.True(session.ApplyItemRemovalOuterLayer(attacker, removal));
        Assert.False(session.ApplyItemRemovalOuterLayer(
            attacker,
            removal with { Effect = new(KnownEffectIds.Berserk, 0, 255, 1) }));

        Assert.Equal(expected, defender.Character.Status);
        Assert.Equal(inPlay, defender.IsInPlay);
    }

    // effhndlr.pas:900-906, viewchar.pas:598-602: unreadying an item that
    // grants Half-Elf or Elf Resistance (effhndlr.pas:1922-1928) runs the
    // handler with removed True; its only lasting result is the d100 it spends.
    [Theory]
    [InlineData(18)]
    [InlineData(95)]
    public void ElfResistanceItemRemovalSpendsTheD100(byte effectId)
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        var draws = new List<(int Min, int Max)>();
        var session = new CombatSession(
            [attacker, CreateCombatant(2, new(2, 1), CombatSide.Enemy, 50)],
            new FixedRandom(50, draws));
        var removal = new EffectRemovalResult(
            true,
            new(EffectId.FromChampions(effectId), 0, 255, 1),
            true,
            true);

        Assert.True(session.ApplyItemRemovalOuterLayer(attacker, removal));

        Assert.Equal([(1, 100)], draws);
        Assert.Empty(session.TakeEvents());
        Assert.Equal(10, attacker.Character.CurrentHitPoints);
    }

    // effhndlr.pas:879-888, viewchar.pas:598-602: unreadying an item that
    // grants effect 15 runs EffSlowPoisonHit with removed True: a fresh
    // effect 15 (10 minutes, the node's strength) and, above 1 hit point,
    // 1 point of damage.
    [Theory]
    [InlineData(10, 9)]
    [InlineData(1, 1)]
    public void PoisonDamageItemRemovalAddsAFreshNodeAndHurts(
        byte hitPoints,
        int expectedHitPoints)
    {
        var (session, attacker, _) = CreateEncounter(defenderHitPoints: 50);
        attacker.Character.CurrentHitPoints = hitPoints;
        var removal = new EffectRemovalResult(
            true,
            new(KnownEffectIds.PoisonDamage, 0, 255, 1),
            true,
            true);

        Assert.True(session.ApplyItemRemovalOuterLayer(attacker, removal));

        Assert.Equal(
            new ActiveEffect(KnownEffectIds.PoisonDamage, 10, 255, 1),
            Assert.Single(attacker.Character.Effects));
        Assert.Equal(expectedHitPoints, attacker.Character.CurrentHitPoints);
    }

    // effhndlr.pas:860-873, viewchar.pas:598-602: unreadying an item that
    // grants Revive as Mad runs EffReviveAsMad with removed True: an Okay
    // wielder is untouched, a down one is revived mad. Another effect 13
    // stays, since the source removes only the node being freed.
    [Theory]
    [InlineData(CreatureStatus.Okay, false)]
    [InlineData(CreatureStatus.Dead, true)]
    public void ReviveAsMadItemRemovalRevivesADownWielder(
        CreatureStatus status,
        bool revived)
    {
        var (session, attacker, _) = CreateEncounter(defenderHitPoints: 50);
        attacker.Character.Status = status;
        attacker.Character.InPlay = status == CreatureStatus.Okay;
        attacker.Character.CurrentHitPoints = status == CreatureStatus.Okay ? (byte)10 : (byte)0;
        attacker.Character.AddEffect(new(KnownEffectIds.ReviveAsMad, 0, 255, 0));
        var removal = new EffectRemovalResult(
            true,
            new(KnownEffectIds.ReviveAsMad, 0, 255, 1),
            true,
            true);

        Assert.True(session.ApplyItemRemovalOuterLayer(attacker, removal));

        Assert.Equal(CreatureStatus.Okay, attacker.Character.Status);
        Assert.Equal(revived, attacker.Character.HasEffect(KnownEffectIds.Animated));
        Assert.Equal(revived ? 20 : 10, attacker.Character.CurrentHitPoints);
        Assert.True(attacker.Character.HasEffect(KnownEffectIds.ReviveAsMad));
    }

    // effhndlr.pas:767-781, viewchar.pas:598-602: unreadying an item that
    // grants Sticks to Snakes in combat runs EffSticksToSnakes with removed
    // True: the message, then EndActions. A strength not above the attacks
    // left removes the first effect 3 (here a cast one ahead of the item's).
    [Theory]
    [InlineData(255, false)]
    [InlineData(1, true)]
    public void SticksToSnakesItemRemovalEndsTheWielderActions(
        byte strength,
        bool removesFirstNode)
    {
        var (session, attacker, _) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 0);
        Assert.True(attacker.GetAttacksRemaining(1) > 0);
        attacker.Initiative = 5;
        attacker.Movement = 3;
        attacker.Character.AddEffect(new(KnownEffectIds.SticksToSnakes, 5, 200, 0));
        var removal = new EffectRemovalResult(
            true,
            new(KnownEffectIds.SticksToSnakes, 0, strength, 1),
            true,
            true);

        Assert.True(session.ApplyItemRemovalOuterLayer(attacker, removal));

        Assert.Equal(0, attacker.Initiative);
        Assert.Equal(0, attacker.Movement);
        Assert.Equal(
            removesFirstNode ? 0 : 1,
            attacker.Character.Effects.Count(
                effect => effect.Id == KnownEffectIds.SticksToSnakes));
        Assert.Contains(
            new CombatEffectMessageEvent(AttackerId, "is fighting with snakes"),
            session.TakeEvents());
    }

    // effhndlr.pas:1004-1013, viewchar.pas:598-602: unreadying an item that
    // grants Mirror Image in combat runs EffMirrorImage with removed True:
    // RollDice(1, 255 div 16 + 1) above 1 prints 'lost an image'.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void MirrorImageItemRemovalRollsTheImageDie(int roll, bool lost)
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        var sides = new List<(int Min, int Max)>();
        var mirrored = new CombatSession(
            [attacker, CreateCombatant(2, new(2, 1), CombatSide.Enemy, 50)],
            new FixedRandom(roll, sides));
        var removal = new EffectRemovalResult(
            true,
            new(KnownEffectIds.MirrorImage, 0, 255, 1),
            true,
            true);

        Assert.True(mirrored.ApplyItemRemovalOuterLayer(attacker, removal));

        Assert.Equal([(1, 16)], sides);
        Assert.Equal(
            lost
                ? [new CombatCreatureMessageEvent(AttackerId, "lost an image", Pause: true)]
                : Array.Empty<CombatEvent>(),
            mirrored.TakeEvents());
    }

    // effhndlr.pas:1579-1597: unreadying an item that grants Reflect Spell
    // in combat spends RollDice(1, 10); a 1 prints 'reflects the spell'.
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ReflectSpellItemRemovalRollsTheReflectDie(int roll, bool reflected)
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        var sides = new List<(int Min, int Max)>();
        var session = new CombatSession(
            [attacker, CreateCombatant(2, new(2, 1), CombatSide.Enemy, 50)],
            new FixedRandom(roll, sides));
        var removal = new EffectRemovalResult(
            true,
            new(KnownEffectIds.ReflectSpell, 0, 255, 1),
            true,
            true);

        Assert.True(session.ApplyItemRemovalOuterLayer(attacker, removal));

        Assert.Equal([(1, 10)], sides);
        Assert.Equal(
            reflected
                ? [new CombatCreatureMessageEvent(AttackerId, "reflects the spell")]
                : Array.Empty<CombatEvent>(),
            session.TakeEvents());
    }

    // effhndlr.pas:1747-1765, viewchar.pas:598-602: unreadying an item that
    // grants Evil Stench prints the line and, when an adjacent enemy fails
    // its type 4 save, gives the wielder effect 118.
    [Theory]
    [InlineData(1, true)]
    [InlineData(20, false)]
    public void EvilStenchItemRemovalPenalizesTheWielderWhenTheSaveFails(
        int roll,
        bool penalized)
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var session = new CombatSession(
            [attacker, CreateCombatant(2, new(6, 5), CombatSide.Enemy, 50)],
            new FixedRandom(roll, []));
        session.Start();

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.EvilStench, 0, 255, 1),
                true,
                true)));

        Assert.Equal(
            penalized,
            attacker.Character.HasEffect(KnownEffectIds.AttackPenaltyTwo));
        Assert.Contains(
            new CombatCreatureMessageEvent(AttackerId, "emits an evil stench"),
            session.TakeEvents());
    }

    // effhndlr.pas:1839-1865, viewchar.pas:598-602: unreadying an item that
    // grants Frighten All Enemies terrifies every enemy of level 3 or below.
    [Fact]
    public void FrightenAllEnemiesItemRemovalTerrifiesLowLevelEnemies()
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(6, 5), CombatSide.Enemy, 50);
        var session = new CombatSession(
            [attacker, enemy],
            new FixedRandom(10, []));
        session.Start();

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.FrightenAllEnemies, 0, 255, 1),
                true,
                true)));

        Assert.True(enemy.Character.HasEffect(KnownEffectIds.Fear));
        Assert.True(enemy.Panicked);
        Assert.False(attacker.Character.HasEffect(KnownEffectIds.Fear));
    }

    // effhndlr.pas:1767-1800, viewchar.pas:598-602: unreadying an item that
    // grants effect 80 drains the wielder's acid pool with that instance id.
    [Fact]
    public void RemoveAcidPoolItemRemovalDrainsThePoolAndPrintsTheLine()
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var session = new CombatSession(
            [attacker, CreateCombatant(2, new(8, 5), CombatSide.Enemy, 50)],
            new FixedRandom(10, []));
        session.Start();
        session.Terrain.CreateAcidPool(attacker.Character.Identity.Id, 7, new(6, 5));

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.RemoveAcidPool, 0, 7, 1),
                true,
                true)));

        Assert.False(session.DrainAcidPool(attacker.Character.Identity.Id, 7));
        Assert.Contains(
            new CombatBottomLineEvent("The acid drains away.."),
            session.TakeEvents());
    }

    // effhndlr.pas:691-698, 1832-1836: unreadying an item that grants
    // effect 81 paralyzes the wielder's target unless it saves.
    [Theory]
    [InlineData(1, true)]
    [InlineData(20, false)]
    public void ParalyzingStrikeItemRemovalParalyzesTheTargetUnlessItSaves(
        int roll,
        bool paralyzed)
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(6, 5), CombatSide.Enemy, 50);
        var session = new CombatSession(
            [attacker, enemy],
            new FixedRandom(roll, []));
        session.Start();
        attacker.Target = enemy.Character.Identity.Id;

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.ParalyzingStrike, 0, 255, 1),
                true,
                true)));

        Assert.Equal(
            paralyzed,
            enemy.Character.HasEffect(KnownEffectIds.Paralyzed));
    }

    [Fact]
    public void ParalyzingStrikeItemRemovalWithoutATargetDoesNothing()
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(6, 5), CombatSide.Enemy, 50);
        var session = new CombatSession(
            [attacker, enemy],
            new FixedRandom(1, []));
        session.Start();
        attacker.Target = null;

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.ParalyzingStrike, 0, 255, 1),
                true,
                true)));

        Assert.False(enemy.Character.HasEffect(KnownEffectIds.Paralyzed));
    }

    // effhndlr.pas:1412-1428, 1866-1869: unreadying an item that grants
    // effect 86 makes the wielder's target save against poison or die.
    [Theory]
    [InlineData(1, true)]
    [InlineData(20, false)]
    public void StrongPoisonItemRemovalPoisonsTheTargetUnlessItSaves(
        int roll,
        bool poisoned)
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(6, 5), CombatSide.Enemy, 50);
        var session = new CombatSession(
            [attacker, enemy],
            new FixedRandom(roll, []));
        session.Start();
        attacker.Target = enemy.Character.Identity.Id;

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.StrongPoisonAttack, 0, 255, 1),
                true,
                true)));

        Assert.Equal(
            poisoned,
            enemy.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.Equal(!poisoned, enemy.IsInPlay);
    }

    // effhndlr.pas:1412-1428, 1871-1874: unreadying an item that grants
    // effect 87 makes the wielder's target save (+1) against poison or die.
    [Theory]
    [InlineData(1, true)]
    [InlineData(20, false)]
    public void SlightPoisonItemRemovalPoisonsTheTargetUnlessItSaves(
        int roll,
        bool poisoned)
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(6, 5), CombatSide.Enemy, 50);
        var session = new CombatSession(
            [attacker, enemy],
            new FixedRandom(roll, []));
        session.Start();
        attacker.Target = enemy.Character.Identity.Id;

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.SlightPoisonAttack, 0, 255, 1),
                true,
                true)));

        Assert.Equal(
            poisoned,
            enemy.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.Equal(!poisoned, enemy.IsInPlay);
    }

    // effhndlr.pas:1880-1885: unreadying an item that grants effect 88
    // paralyzes a target whose race is above Qualinesti elf unless it saves.
    [Theory]
    [InlineData(Race.Human, 1, true)]
    [InlineData(Race.Human, 20, false)]
    [InlineData(Race.QualinestiElf, 1, false)]
    public void GhoulParalysisItemRemovalParalyzesOnlyNonElvenTargets(
        Race race,
        int roll,
        bool paralyzed)
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var enemy = CreateCombatant(
            2,
            new(6, 5),
            CombatSide.Enemy,
            50,
            race);
        var session = new CombatSession(
            [attacker, enemy],
            new FixedRandom(roll, []));
        session.Start();
        attacker.Target = enemy.Character.Identity.Id;

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.GhoulParalysis, 0, 255, 1),
                true,
                true)));

        Assert.Equal(
            paralyzed,
            enemy.Character.HasEffect(KnownEffectIds.Paralyzed));
    }

    // effhndlr.pas:2048-2063, viewchar.pas:598-602: unreadying an item that
    // grants effect 112 prints 'gets zapped' for the wielder.
    [Fact]
    public void ZapAttackerItemRemovalPrintsGetsZappedWithoutDamage()
    {
        var attacker = CreateCombatant(1, new(5, 5), CombatSide.Player, 10);
        var session = new CombatSession(
            [attacker, CreateCombatant(2, new(6, 5), CombatSide.Enemy, 50)],
            new FixedRandom(10, []));
        session.Start();

        Assert.True(session.ApplyItemRemovalOuterLayer(
            attacker,
            new EffectRemovalResult(
                true,
                new(KnownEffectIds.ZapAttacker, 0, 255, 1),
                true,
                true)));

        Assert.Equal(10, attacker.Character.CurrentHitPoints);
        Assert.Contains(
            new CombatCreatureMessageEvent(AttackerId, "gets zapped", Pause: true),
            session.TakeEvents());
    }

    private sealed class FixedRandom(int value, List<(int Min, int Max)> draws) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive)
        {
            draws.Add((minimumInclusive, maximumInclusive));
            return value;
        }
    }

    // effhndlr.pas:2086-2093 EffDisruption: KillCreature "is disrupted"
    // after the hit sound; RollAttacks skips ProcessAttackResult for the
    // out-of-play defender, and the hit counts, so no miss line follows.
    [Fact]
    public void DisruptionKillsWithoutAnAttackLine()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        defender.Character.Identity.SetCharacterType(0x02);
        defender.Character.Runtime.LevelUndead = 2;
        attacker.Character.AddEffect(new(KnownEffectIds.Disruption, 0, 1, 0));

        var result = new CombatAttackCommand(new SequenceRandom(20, 1))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 8));

        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                new CombatCreatureMessageEvent(DefenderId, "is disrupted"),
                new CombatCreatureDownedEvent(DefenderId),
                // fxengine.pas:258-259.
                new CombatPauseEvent(),
                new CombatMessageWindowClearedEvent()),
            Shown(result));
    }

    // Opportunity attacks run through MakeAttack and RollAttacks too, with
    // fromBehind 1 (cbtacts.pas:520), so the line reads "(from behind)".
    [Fact]
    public void OpportunityAttackIsFromBehind()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.SetPrimaryWeapon(new(2, 1, 4));

        var hit = new CombatAttackCommand(new SequenceRandom(20, 3))
            .ExecuteOpportunity(session, attacker, defender);

        Assert.Equal(
            MakeAttack(
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(CombatAttackManner.FromBehind, true, 3)),
            Shown(hit));
    }

    // cbtacts.pas:917-919: MakeAttack flies a second missile whenever the
    // readied primary weapon (equipped[0]) is of item type 28 or 29, even
    // for a melee attack; other types fly none.
    [Theory]
    [InlineData(27, false)]
    [InlineData(28, true)]
    [InlineData(29, true)]
    [InlineData(30, false)]
    public void PrimaryWeaponOfType28Or29FliesASecondMissile(byte type, bool flies)
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.SetPrimaryWeapon(new(2, 1, 4, ItemType: new ItemTypeId(type)));

        var result = new CombatAttackCommand(new SequenceRandom(1))
            .ExecuteEquipped(session, attacker, defender);

        var frame = Assert.IsType<CombatAttackFrameEvent>(Shown(result)[0]);
        Assert.False(frame.Missile);
        Assert.Equal(flies ? new ItemTypeId(type) : null, frame.PrimaryMissileType);
    }

    [Fact]
    public void EncounterActionCollectsAttackEvents()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        var result = new CombatAttackCommand(new SequenceRandom(1))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 8));

        var action = new CombatEncounterAction(
            1,
            AttackerId,
            new(CombatAiIntent.MeleeAttack, DefenderId),
            Attack: result);

        Assert.Equal(result.Events, action.Events);
    }

    // The swing events without the side-panel prints, which have their
    // own tests.
    private static IReadOnlyList<CombatEvent> Shown(CombatAttackResult result) =>
        result.Events.Where(item => item is not CombatCreatureInfoEvent).ToArray();

    // cbtacts.pas:898 and 911: MakeAttack marks the panel dirty and prints
    // the attacker before its attack frame, as the attacker stands before
    // the swings.
    [Fact]
    public void MakeAttackPrintsTheAttackerFirst()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 3);

        var result = new CombatAttackCommand(new SequenceRandom(20, 8))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 8));

        var print = Assert.IsType<CombatCreatureInfoEvent>(result.Events[0]);
        Assert.True(print.MarkDirty);
        Assert.Equal(CombatCreatureInfoSnapshot.Capture(attacker), print.Info);
        Assert.IsType<CombatAttackFrameEvent>(result.Events[1]);
    }

    // cbtacts.pas:910-914 and 955-958: MakeAttack shows the attack frame
    // before its swings and the normal frame after them.
    private static IReadOnlyList<CombatEvent> MakeAttack(
        params CombatEvent[] events) =>
    [
        new CombatAttackFrameEvent(AttackerId, DefenderId, Missile: false),
        .. events,
        new CombatAttackFrameEndedEvent(AttackerId),
    ];

    private static CombatAttackEvent Attack(
        CombatAttackManner manner,
        bool hit,
        byte shownDamage) =>
        new(AttackerId, DefenderId, manner, hit, shownDamage);

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender)
        CreateEncounter(byte defenderHitPoints)
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        attacker.InitiativeModifier = 5;
        var defender = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy,
            defenderHitPoints);
        var session = new CombatSession(
            [attacker, defender],
            new SequenceRandom(1, 1, 1, 1));
        session.Start();
        session.BeginRound();
        return (session, attacker, defender);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        byte hitPoints,
        Race race = Race.Human) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    race,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = hitPoints,
                MaximumHitPoints = hitPoints,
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

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(
                index < values.Length ? values[index++] : minimumInclusive,
                minimumInclusive,
                maximumInclusive);
    }
}
