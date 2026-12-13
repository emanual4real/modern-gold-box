using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatRangedAttackCommandTests
{
    [Fact]
    public void HitsAtRangeAndConsumesAmmunition()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(3, 1, 6, 0, Range: 6, Ranged: true, ConsumesAmmunition: true));
        session.End();
        session.Start();
        session.BeginRound();
        var ammunition = CreateAmmunition(3);

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 4, 1)))
            .Execute(session, attacker, defender, ammunition);

        Assert.True(result.Attack.Hit);
        Assert.Equal(1, result.Attack.Hits);
        Assert.Equal(4, result.Attack.DamageApplied);
        Assert.Equal(2, result.AmmunitionConsumed);
        Assert.Equal(1, ammunition.Quantity);
        // cbtacts.pas:910-916 and 955-958: MakeAttack's attack frame flies
        // the missile before the swings, and the normal frame returns after.
        Assert.Equal(
            new CombatAttackFrameEvent(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id,
                Missile: true),
            result.Attack.Events[0]);
        Assert.Equal(
            new CombatAttackFrameEndedEvent(attacker.Character.Identity.Id),
            result.Attack.Events[^1]);
    }

    // charhlp.pas:1656 and cbtacts.pas:915-919: a sling fires with no
    // ammunition item, so MakeAttack flies no weapon missile, only the
    // type 28 missile of the readied sling.
    [Fact]
    public void SlingFiresWithoutAmmunitionAndFliesOnlyItsOwnMissile()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(
            2, 1, 4, Range: 21, Ranged: true, ItemType: new ItemTypeId(28)));
        session.End();
        session.Start();
        session.BeginRound();

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new SequenceRandom(20, 3, 1)))
            .Execute(session, attacker, defender);

        Assert.Equal(0, result.AmmunitionConsumed);
        Assert.Equal(
            new CombatAttackFrameEvent(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id,
                Missile: false,
                new ItemTypeId(28)),
            result.Attack.Events[0]);
    }

    [Fact]
    public void PlusZeroDistantMissileIsAvoidedBeforeDamage()
    {
        // effhndlr.pas:1205-1218 avoids distant plus-zero missiles.
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(2, 1, 6, Plus: 0, Range: 6, Ranged: true));
        defender.Character.AddEffect(new(
            KnownEffectIds.ProtectionFromNormalMissiles,
            0,
            1,
            0));

        var result = new CombatRangedAttackCommand(
            new CombatAttackCommand(new FixedRandom(20)))
            .Execute(session, attacker, defender);

        Assert.True(result.MissedViaAvoidance);
        Assert.False(result.Attack.Hit);
        Assert.Equal(0, result.Attack.DamageApplied);
        Assert.Equal(10, defender.Character.CurrentHitPoints);
    }

    [Fact]
    public void RejectsBlockedLineOfSight()
    {
        var (session, attacker, defender) =
            CreateEncounter(new BlockingArenaMap(new(3, 1)), new(1, 1), new(5, 1));
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 6, Ranged: true));

        Assert.Throws<InvalidOperationException>(() =>
            new CombatRangedAttackCommand(
                new CombatAttackCommand(new FixedRandom(20)))
                .Execute(session, attacker, defender));
    }

    [Fact]
    public void RejectsInsufficientAmmunition()
    {
        var (session, attacker, defender) =
            CreateEncounter(new OpenArenaMap(), new(1, 1), new(3, 1));
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 6, Ranged: true, ConsumesAmmunition: true));
        var ammunition = CreateAmmunition(0);

        Assert.Throws<InvalidOperationException>(() =>
            new CombatRangedAttackCommand(
                new CombatAttackCommand(new FixedRandom(20)))
                .Execute(session, attacker, defender, ammunition));
    }

    [Theory]
    [InlineData(1, 100, true)]
    [InlineData(50, 50, true)]
    [InlineData(51, 50, false)]
    [InlineData(100, 99, false)]
    public void AvoidMissileUsesD100Threshold(
        int d100,
        byte chance,
        bool expected)
    {
        // effhndlr.pas:1205-1218: d100 <= chance avoids a distant missile.
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 4, Ranged: true));
        var defender = CreateCombatant(2, new(3, 1), CombatSide.Enemy);

        Assert.Equal(expected, CombatRangedAttackCommand.AvoidMissile(
            attacker,
            defender,
            d100,
            chance));
    }

    [Fact]
    public void AvoidMissileRequiresReadiedWeaponAndDistanceAboveOne()
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var close = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        Assert.False(CombatRangedAttackCommand.AvoidMissile(
            attacker,
            close,
            1,
            100));

        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 4, Ranged: true));
        Assert.False(CombatRangedAttackCommand.AvoidMissile(
            attacker,
            close,
            1,
            100));
    }

    [Theory]
    [InlineData(2, 6, 0)]
    [InlineData(4, 6, 2)]
    [InlineData(6, 6, 5)]
    [InlineData(8, 6, 5)]
    public void AppliesSourceRangeBands(
        int doubledDistance,
        byte range,
        int expected)
    {
        Assert.Equal(
            expected,
            CombatRangedAttackCommand.RangePenalty(doubledDistance, range));
    }

    private static (CombatSession, CombatantState, CombatantState) CreateEncounter(
        ICombatArenaMap arena,
        CombatPosition playerPosition,
        CombatPosition enemyPosition)
    {
        var player = CreateCombatant(1, playerPosition, CombatSide.Player);
        player.InitiativeModifier = 5;
        var enemy = CreateCombatant(2, enemyPosition, CombatSide.Enemy);
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1),
            arenaMap: arena);
        session.Start();
        session.BeginRound();
        return (session, player, enemy);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side) =>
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
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private static Item CreateAmmunition(byte quantity) =>
        new(
            new(1),
            "Synthetic arrows",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Quantity = quantity,
        };

    private sealed class OpenArenaMap : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class BlockingArenaMap(CombatPosition blocked) : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) =>
            position == blocked ? 2 : 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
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
