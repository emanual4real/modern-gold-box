using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsAttackResolverTests
{
    // charhlp.pas:1308-1339 InflictDamage.
    [Theory]
    [InlineData(4, CreatureStatus.Okay, 6, 0)]
    [InlineData(10, CreatureStatus.Unconscious, 0, 0)]
    [InlineData(13, CreatureStatus.Dying, 0, 3)]
    [InlineData(20, CreatureStatus.Dead, 0, 0)]
    public void DamageTakesTheCreatureOutAsTheSourceDoes(byte damage, CreatureStatus status, int hitPoints, int dyingTurns)
    {
        var fight = new Fight();
        var target = fight.Creature(1, CombatSide.Enemy);
        target.Initiative = 5;

        fight.Resolver.InflictDamage(target, damage);

        Assert.Equal(status, target.Character.Status);
        Assert.Equal(hitPoints, target.Character.CurrentHitPoints);
        Assert.Equal(dyingTurns, target.DyingTurns);
        var down = status != CreatureStatus.Okay;
        Assert.Equal(!down, target.Character.InPlay);
        Assert.Equal(down ? 0 : 5, target.Initiative);
        Assert.Equal(down ? ["team 1"] : [], fight.Services.Log);
    }

    // cbtacts.pas:916-949: the arrows lose the attacks made; a shooter passes the arrows, not the bow.
    [Fact]
    public void ShootingUsesUpTheArrows()
    {
        var fight = new Fight();
        var (shooter, target) = (fight.Creature(1, CombatSide.Player), fight.Creature(2, CombatSide.Enemy, x: 5));
        var arrows = Fight.Give(shooter, Arrows, quantity: 10);
        Fight.Give(shooter, Bow);
        shooter.AttacksLeft1 = 2;

        fight.Resolver.MakeComputerAttack(shooter, target, true);

        Assert.Equal(8, arrows.Quantity);
        Assert.Contains("missile 3", fight.Services.Log);
    }

    // cbtacts.pas:928-946: a used-up thrown weapon leaves the character and joins the treasure.
    [Fact]
    public void TheLastThrownWeaponDropsIntoTheTreasure()
    {
        var fight = new Fight();
        var (thrower, target) = (fight.Creature(1, CombatSide.Player), fight.Creature(2, CombatSide.Enemy, x: 3));
        Fight.Give(thrower, Dart, quantity: 1);
        thrower.AttacksLeft1 = 1;

        fight.Resolver.MakePlayerAttack(thrower, target);

        Assert.Empty(thrower.Character.Inventory);
        Assert.Equal(Dart, Assert.Single(fight.State.ThrownTreasure).Type.Value);
    }

    private const byte Arrows = 3 + 60;
    private const byte Bow = 2;
    private const byte Dart = 9;

    private sealed class Fight
    {
        private readonly List<CombatantState> creatures = [];
        private readonly ReadiedItemQuery items = new(new BaseItemCatalog(
        [
            new(new(Bow), new(0, 2, 1, 6, 0, 4, 0, 0, 0, 1, 6, 0, 8, 0, 0x09)),
            new(new(Arrows), new(11, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)),
            new(new(Dart), new(0, 1, 1, 3, 0, 4, 0, 0, 0, 1, 3, 0, 4, 0, 0x14)),
        ]));

        public Fight()
        {
            var arena = new CombatArenaGrid(new ChampionsCombatPolicy(), 1);
            var finder = new TargetFinder<CombatantState>(
                arena, creatures, new OnesRandom(), new NoTargetVeto<CombatantState>());
            Resolver = new ChampionsAttackResolver(State, finder, items, new OnesRandom(), Services);
        }

        public ChampionsFightState State { get; } = new(new CombatArenaGrid(new ChampionsCombatPolicy(), 1));

        public RecordingServices Services { get; } = new();

        public ChampionsAttackResolver Resolver { get; }

        public CombatantState Creature(int id, CombatSide side, int x = 1)
        {
            var character = new Character(
                new CharacterIdentity(new(id), $"C{id}", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new() { BaseThac0 = 20, BaseArmorClass = 10, MovementBase = 12 },
            };
            var creature = new CombatantState(character, side, new(x, 1), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
            creatures.Add(creature);
            return creature;
        }

        public static Item Give(CombatantState creature, byte type, byte quantity = 0)
        {
            var item = new Item(new(type), "item", new(type), new StandardItemData(0, 0, 0)) { Equipped = true, Quantity = quantity };
            creature.Character.AddItem(item);
            return item;
        }
    }

    private sealed class OnesRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }

    private sealed class RecordingServices : IAttackServices<CombatantState, Item>
    {
        public List<string> Log { get; } = [];

        public sbyte PartyThac0Modifier => 0;

        public sbyte MonsterThac0Modifier => 0;

        public void TriggerEffects(CombatantState creature, int condition)
        {
        }

        public CombatantState? SetCurrentCreature(CombatantState? creature) => null;

        public void RemoveInvisibility(CombatantState creature)
        {
        }

        public void RemoveEffectsAtZeroHitPoints(CombatantState creature)
        {
        }

        public void RemoveSpell(CombatantState creature, byte spell)
        {
        }

        public void TeamMemberDown(int side) => Log.Add($"team {side}");

        public bool IconVisible(CombatantState creature) => true;

        public void CreatureDowned(CombatantState creature) => Log.Add("downed");

        public void AnimateMissile(CombatantState attacker, CombatantState defender, Item weapon) => Log.Add($"missile {(weapon.Type.Value == Arrows ? 3 : weapon.Type.Value)}");

        public void ShowAttack(CombatantState attacker, CombatantState defender, int manner, byte shownDamage, bool hit)
        {
        }
    }
}
