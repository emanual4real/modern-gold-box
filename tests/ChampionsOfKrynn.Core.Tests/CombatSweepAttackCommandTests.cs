using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSweepAttackCommandTests
{
    [Fact]
    public void ExecutesOneAttackPerSelectedWeakTargetAndEndsActions()
    {
        // cbtacts.pas:608-652; combat.pas:514-520.
        var attacker = Create(
            1,
            new(1, 1),
            CombatSide.Player,
            level: 3,
            iconDimensions: 1);
        attacker.Character.Abilities[Ability.Dexterity] = new(25, 25);
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        var veteran = Create(
            2,
            new(1, 0),
            CombatSide.Enemy,
            level: 4,
            iconDimensions: 1);
        var firstWeak = Create(
            3,
            new(2, 1),
            CombatSide.Enemy,
            level: 0,
            iconDimensions: 1);
        var selectedWeak = Create(
            4,
            new(1, 2),
            CombatSide.Enemy,
            level: 0,
            iconDimensions: 1);
        var session = new CombatSession(
            [attacker, veteran, firstWeak, selectedWeak],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        attacker.SweepTargets = 2;

        var result = new CombatAttackCommand(new FixedRandom(20)).ExecuteSweep(
            session,
            attacker,
            selectedWeak,
            new CombatAttackProfile(1, 1, 4));

        Assert.NotNull(result);
        Assert.Equal(
            [selectedWeak, firstWeak],
            result.Attacks.Select(attack => attack.Target));
        Assert.Equal(
            [1, 1],
            result.Attacks.Select(attack => attack.Result.AttacksAttempted));
        Assert.Equal(6, firstWeak.Character.CurrentHitPoints);
        Assert.Equal(6, selectedWeak.Character.CurrentHitPoints);
        Assert.Equal(10, veteran.Character.CurrentHitPoints);
        Assert.Equal(1, firstWeak.AttacksTaken);
        Assert.Equal(1, selectedWeak.AttacksTaken);
        Assert.Equal(0, attacker.Initiative);
        Assert.Equal(0, attacker.Movement);
        Assert.Equal(firstWeak.Character.Identity.Id, attacker.TargetId);
    }

    [Fact]
    public void LauncherSweepUsesTheReadiedLauncherDamage()
    {
        // cbtacts.pas:648: each swept target takes MakeAttack with no weapon
        // argument, so a readied launcher sweeps with its own damage
        // (CalcWeaponDamage, cbtacts.pas:274-276); a maximum 1d6 roll is 6.
        var (session, attacker, weak, other) = CreateSweep();
        attacker.SetPrimaryWeapon(new(
            2,
            1,
            6,
            Range: 10,
            Ranged: true,
            ConsumesAmmunition: true));

        var result = new CombatAttackCommand(new FixedRandom(20))
            .ExecuteSweep(session, attacker, weak);

        Assert.NotNull(result);
        Assert.Equal(
            [weak, other],
            result.Attacks.Select(attack => attack.Target));
        Assert.Equal(4, weak.Character.CurrentHitPoints);
        Assert.Equal(4, other.Character.CurrentHitPoints);
        Assert.Equal(0, attacker.Initiative);
    }

    [Fact]
    public void FirstSweptTargetAlsoTakesThePhaseTwoSwings()
    {
        // SOURCE DEFECT: SweepAttack sets curAtt[1] := 1 but leaves
        // attackPhase at BeginRound's 2 (cbtacts.pas:646-648), so the first
        // MakeAttack's RollAttacks swings phase 2 and then phase 1
        // (lines 829-858); the next target starts at phase 1. Round 1 rates
        // 2 and 2 give one attack in each phase; 1d4 maximum hits are 4.
        var (session, attacker, weak, other) = CreateSweep();
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 1;
        // cbtacts.pas:274-276: the phase-2 swing rolls curRolls/curDice/
        // curMod[2] (runtime index 1), here the weapon's 1d4.
        attacker.Character.Runtime.SetCurrentProfile(1, 0, 1, 4, 0);

        var result = new CombatAttackCommand(new FixedRandom(20))
            .ExecuteSweep(session, attacker, weak);

        Assert.NotNull(result);
        Assert.Equal(
            [2, 1],
            result.Attacks.Select(attack => attack.Result.AttacksAttempted));
        Assert.Equal(2, weak.Character.CurrentHitPoints);
        Assert.Equal(6, other.Character.CurrentHitPoints);
        Assert.Equal(0, attacker.GetAttacksRemaining(2));
        Assert.Equal(1, attacker.AttackForm);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TauntedSweeperPutsTheYellTargetSecond(bool taunted)
    {
        // cbtacts.pas:623 CountTargets(att, 1): a creature under effect 91
        // has the yell target swapped to slot 1 (charhlp.pas:1406-1419);
        // lines 637-640 then swap the defender into slot 1, so the yell
        // target takes the defender's old slot and is swept second.
        var sweeper = Create(
            1,
            new(1, 1),
            CombatSide.Enemy,
            level: 3,
            iconDimensions: 1);
        sweeper.Character.Abilities[Ability.Dexterity] = new(25, 25);
        sweeper.SetPrimaryWeapon(new(2, 1, 4));
        var first = Create(2, new(2, 1), CombatSide.Player, level: 0, iconDimensions: 1);
        var defender = Create(3, new(1, 2), CombatSide.Player, level: 0, iconDimensions: 1);
        var kender = Create(4, new(0, 1), CombatSide.Player, level: 0, iconDimensions: 1);
        var session = new CombatSession(
            [sweeper, first, defender, kender],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        sweeper.SweepTargets = 2;
        session.YellTarget = kender.Character.Identity.Id;
        Assert.Equal(
            [first, defender, kender],
            session.GetAdjacentEnemyTargets(sweeper.Character.Identity.Id)
                .Select(entry => entry.Target));
        if (taunted)
        {
            sweeper.Character.AddEffect(new(KnownEffectIds.Taunted, 0, 255, 0));
        }

        var result = new CombatAttackCommand(new FixedRandom(1)).ExecuteSweep(
            session,
            sweeper,
            defender,
            new CombatAttackProfile(1, 1, 4));

        Assert.NotNull(result);
        Assert.Equal(
            taunted ? [defender, kender] : [defender, first],
            result.Attacks.Select(attack => attack.Target));
    }

    [Fact]
    public void EffectHandlerListsKeepTheirOrderForATauntedCreature()
    {
        // effhndlr.pas:1447 and the other handlers call BuildTargetList
        // directly, without CountTargets' yell swap.
        var (session, attacker, weak, other) = CreateSweep();
        attacker.Character.AddEffect(new(KnownEffectIds.Taunted, 0, 255, 0));
        session.YellTarget = other.Character.Identity.Id;

        Assert.Equal(
            [weak, other],
            session.GetAdjacentEnemyTargets(attacker.Character.Identity.Id)
                .Select(entry => entry.Target));
        Assert.Equal(
            [other, weak],
            session.GetAdjacentEnemyTargets(
                    attacker.Character.Identity.Id,
                    countTargets: true)
                .Select(entry => entry.Target));
    }

    [Fact]
    public void UnconfiguredWeaponSweepUsesTheCurrentDamageProfile()
    {
        // cbtacts.pas:274-276: curRolls[1] d curDice[1] + curMod[1];
        // maximum rolls of 2d3 + 1 are 7.
        var (session, attacker, weak, other) = CreateSweep();
        attacker.Character.Runtime.SetCurrentProfile(0, 1, 2, 3, 1);

        var result = new CombatAttackCommand(new FixedRandom(20))
            .ExecuteSweep(session, attacker, weak);

        Assert.NotNull(result);
        Assert.Equal(
            [weak, other],
            result.Attacks.Select(attack => attack.Target));
        Assert.Equal(3, weak.Character.CurrentHitPoints);
        Assert.Equal(3, other.Character.CurrentHitPoints);
    }

    [Fact]
    public void UnconfiguredWeaponWithNoDamageRollsDoesNotSweep()
    {
        // Unimplemented: the source sweeps for curMod[1] alone
        // (cbtacts.pas:272-278); a profile with no rolls is not
        // representable, so the port does not sweep.
        var (session, attacker, weak, other) = CreateSweep();
        attacker.Character.Runtime.SetCurrentProfile(0, 1, 0, 0, 1);

        var result = new CombatAttackCommand(new FixedRandom(20))
            .ExecuteSweep(session, attacker, weak);

        Assert.Null(result);
        Assert.Equal(10, weak.Character.CurrentHitPoints);
        Assert.Equal(10, other.Character.CurrentHitPoints);
    }

    private static (
        CombatSession Session,
        CombatantState Attacker,
        CombatantState Weak,
        CombatantState Other) CreateSweep()
    {
        var attacker = Create(
            1,
            new(1, 1),
            CombatSide.Player,
            level: 3,
            iconDimensions: 1);
        attacker.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var weak = Create(
            2,
            new(2, 1),
            CombatSide.Enemy,
            level: 0,
            iconDimensions: 1);
        var other = Create(
            3,
            new(1, 2),
            CombatSide.Enemy,
            level: 0,
            iconDimensions: 1);
        var session = new CombatSession(
            [attacker, weak, other],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        attacker.SweepTargets = 2;
        return (session, attacker, weak, other);
    }

    [Fact]
    public void AdjacentEnemyListUsesGridOrderAndExcludesAlliesAndDistantTargets()
    {
        var attacker = Create(1, new(2, 2), CombatSide.Player, level: 3, iconDimensions: 1);
        var northAlly = Create(2, new(2, 1), CombatSide.Player, level: 0, iconDimensions: 1);
        var eastEnemy = Create(3, new(3, 2), CombatSide.Enemy, level: 0, iconDimensions: 1);
        var southEnemy = Create(4, new(2, 3), CombatSide.Enemy, level: 0, iconDimensions: 1);
        var distantEnemy = Create(5, new(4, 2), CombatSide.Enemy, level: 0, iconDimensions: 1);

        var session = new CombatSession(
            [attacker, northAlly, eastEnemy, southEnemy, distantEnemy],
            new FixedRandom(1));

        var targets = session.GetAdjacentEnemyTargets(
            attacker.Character.Identity.Id);

        Assert.Equal(
            [eastEnemy, southEnemy],
            targets.Select(entry => entry.Target));
    }

    private static CombatantState Create(
        int id,
        CombatPosition position,
        CombatSide side,
        sbyte level,
        byte iconDimensions = 0)
    {
        var character = new Character(
            new(
                new(id),
                $"C{id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new()
            {
                BaseThac0 = 20,
                BaseArmorClass = 10,
                HighestLevel = level,
                MovementBase = 12,
            },
            Appearance = new()
            {
                IconDimensions = iconDimensions,
            },
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        return new(character, side, position, side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
