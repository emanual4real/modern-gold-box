using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtacts.pas:829-858 RollAttacks: one MakeAttack swings every phase
/// from attackPhase down to 1, while curAtt[phase] &gt; 0 and the defender
/// is not down, setting attackPhase to each swing's phase (line 833).
/// BeginRound leaves attackPhase at 2. On round 1 a half-attack rate r
/// gives (r + 1) div 2 attacks (AttacksFromRate, lines 598-606): rates
/// 4 and 2 give two phase-1 attacks and one phase-2 attack.
/// </summary>
public sealed class CombatAttackPhaseLoopTests
{
    private static readonly CharacterId AttackerId = new(1);
    private static readonly CharacterId DefenderId = new(2);

    [Fact]
    public void OneCallSwingsPhaseTwoThenPhaseOne()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);
        Assert.Equal(2, attacker.AttackPhase);

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 3, 20, 4, 20, 5))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(3, result.AttacksAttempted);
        Assert.Equal(2, result.PhaseOneAttacksAttempted);
        Assert.Equal(3, result.Hits);
        Assert.Equal(12, result.DamageRolled);
        Assert.Equal(38, defender.Character.CurrentHitPoints);
        Assert.Equal(0, attacker.GetAttacksRemaining(1));
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
        Assert.Equal(1, attacker.AttackPhase);
        // Lines 866-872: no attacks left, so EndActions.
        Assert.Equal(0, attacker.Initiative);
        Assert.Equal(0, attacker.Movement);
        Assert.Equal(
            [
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 3),
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 4),
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 5),
            ],
            Swings(result));
    }

    // cbtacts.pas:274-276: CalcWeaponDamage rolls curRolls/curDice/
    // curMod[phase]. The phase-2 swing rolls the creature's second profile
    // (runtime index 1, copied from unarmed[2] by RecalcStats,
    // charhlp.pas:714-718), not the readied weapon; phase 1 keeps the
    // weapon's 1d8.
    [Fact]
    public void PhaseTwoSwingRollsTheSecondDamageProfile()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);
        attacker.SetPrimaryWeapon(new(2, 1, 8));
        attacker.Character.Runtime.SetCurrentProfile(1, 0, 3, 10, 2);

        var result = new CombatAttackCommand(
            new SequenceRandom(20, 10, 9, 8, 20, 4, 20, 5))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(3, result.Hits);
        Assert.Equal(38, result.DamageRolled);
        Assert.Equal(12, defender.Character.CurrentHitPoints);
        Assert.Equal(
            [
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 29),
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 4),
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 5),
            ],
            Swings(result));
    }

    // fxengine.pas:619-629 RollDice: each die adds Random(b) + 1, so a
    // zero-sided phase-2 die still draws and adds 1; with no rolls only
    // curMod[2] is dealt (fxengine.pas:625).
    [Theory]
    [InlineData(2, 0, 1, new[] { 20, 7, 7, 20, 4, 20, 5 }, 3)]
    [InlineData(0, 6, 3, new[] { 20, 20, 4, 20, 5 }, 3)]
    public void PhaseTwoDiceFollowRollDice(
        byte rolls,
        byte dice,
        sbyte modifier,
        int[] draws,
        byte phaseTwoDamage)
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);
        attacker.Character.Runtime.SetCurrentProfile(1, 0, rolls, dice, modifier);

        var result = new CombatAttackCommand(new SequenceRandom(draws))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(
            [
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, phaseTwoDamage),
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 4),
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 5),
            ],
            Swings(result));
    }

    // Line 831: the while test reads defDowned, so a defender downed in
    // phase 2 ends the loop with the phase-1 attacks unspent.
    [Fact]
    public void DownedDefenderLeavesTheLowerPhaseUnspent()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 3);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);

        var result = new CombatAttackCommand(new SequenceRandom(20, 8))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.Equal(0, result.PhaseOneAttacksAttempted);
        Assert.False(defender.IsInPlay);
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
        Assert.Equal(2, attacker.GetAttacksRemaining(1));
        Assert.Equal(2, attacker.AttackPhase);
        Assert.NotEqual(0, attacker.Initiative);
    }

    // Line 829: the loop starts at attackPhase, so phase 2 is not swung
    // once attackPhase is 1.
    [Fact]
    public void PhaseOneStartLeavesPhaseTwoUnspent()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);
        attacker.AttackPhase = 1;

        var result = new CombatAttackCommand(new SequenceRandom(20, 3, 20, 4))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(2, result.AttacksAttempted);
        Assert.Equal(0, attacker.GetAttacksRemaining(1));
        Assert.Equal(1, attacker.GetAttacksRemaining(2));
        Assert.NotEqual(0, attacker.Initiative);
    }

    // Lines 859-862: anyHit spans both phases, so three misses give one
    // miss sound and one "and Misses" line.
    [Fact]
    public void MissesInEveryPhaseGiveOneMissLine()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);

        var result = new CombatAttackCommand(new SequenceRandom(1, 1, 1))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(3, result.AttacksAttempted);
        Assert.Equal(
            [
                new CombatSoundEvent(CombatSoundCue.Miss),
                Attack(false, 0),
            ],
            Swings(result));
    }

    // A hit in phase 2 sets anyHit, so phase-1 misses print nothing.
    [Fact]
    public void PhaseTwoHitSuppressesTheMissLine()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);

        var result = new CombatAttackCommand(new SequenceRandom(20, 6, 1, 1))
            .Execute(session, attacker, defender, new CombatAttackProfile(2, 1, 8));

        Assert.Equal(3, result.AttacksAttempted);
        Assert.Equal(
            [
                new CombatSoundEvent(CombatSoundCue.Hit),
                Attack(true, 6),
            ],
            Swings(result));
    }

    // The profile's attack count caps phase-1 swings only (the ranged
    // ammunition limit RecalcAttacksLeft puts on curAtt[1], lines 581-588);
    // phase 2 still swings its own attacks.
    [Fact]
    public void ProfileAttackCountCapsOnlyPhaseOne()
    {
        var (session, attacker, defender) = CreateEncounter(defenderHitPoints: 50);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 4, secondaryHalfAttackRate: 2);

        var result = new CombatAttackCommand(new SequenceRandom(1, 1))
            .Execute(session, attacker, defender, new CombatAttackProfile(1, 1, 8));

        Assert.Equal(2, result.AttacksAttempted);
        Assert.Equal(1, result.PhaseOneAttacksAttempted);
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
        Assert.Equal(1, attacker.GetAttacksRemaining(1));
    }

    private static IReadOnlyList<CombatEvent> Swings(CombatAttackResult result) =>
        result.Events
            .Where(item => item is not CombatCreatureInfoEvent
                and not CombatAttackFrameEvent
                and not CombatAttackFrameEndedEvent)
            .ToArray();

    private static CombatAttackEvent Attack(bool hit, byte shownDamage) =>
        new(AttackerId, DefenderId, CombatAttackManner.Normal, hit, shownDamage);

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender)
        CreateEncounter(byte defenderHitPoints)
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        attacker.InitiativeModifier = 5;
        // cbtacts.pas:274-276: phase-2 swings roll curRolls/curDice/
        // curMod[2] (runtime index 1), here the same 1d8 as phase 1.
        attacker.Character.Runtime.SetCurrentProfile(
            1,
            attacker.Character.Runtime.CurrentAttacks[1],
            1,
            8,
            0);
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
        byte hitPoints) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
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
