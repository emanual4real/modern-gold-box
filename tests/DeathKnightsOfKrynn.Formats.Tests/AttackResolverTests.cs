using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtacts.pas (DKK): MakeAttack 888-966, RollAttacks 781-870, NoteAttackDirection 872-883,
// IsBackstab 1255-1280, ApplyRangePenalty 967-990, CalcWeaponDamage 307-321, ProcessAttackResult 330-400;
// fxengine.pas AttackRoll 604-629; charhlp.pas InflictDamage 1323-1351 and DirTowardTarget 1720-1756.
public sealed class AttackResolverTests
{
    private const byte Sword = 1;
    private const byte Bow = 3;
    private const byte Spear = 4;
    private const byte Arrows = 30;
    private const int Thief = (int)CharacterClass.Thief;

    internal static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Sword] = new(0, 1, 2, 4, 1, 0, 0, 0, 0, 1, 8, 0, 0, 0xFF, 0x04, 0);
        items[Bow] = new(0, 2, 0, 0, 0, 2, 0, 0, 0, 1, 6, 0, 9, 0xFF, 0x09, 0);
        items[Spear] = new(0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 6, 0, 3, 0xFF, 0x14, 0);
        items[Arrows] = new(8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        return new BaseItemTable(items);
    }

    internal static Item It(byte type, bool equipped = true, byte quantity = 0, byte effect = 0) =>
        new("Item " + type, type, [0, 0, 0], 0, 0, equipped, 0, false, 0, quantity, 0, 0, effect, 0, null);

    // The character holds armor class as shown, 60 minus the byte the source stores.
    internal static RoundCreature At(
        sbyte side,
        int x,
        int y = 5,
        int hitPoints = 20,
        byte thac0 = 20,
        int shownArmorClass = 50,
        byte iconDimensions = 1,
        params Item[] items)
    {
        var character = CombatRollsTests.Character(saves: 10);
        var levels = character.Progression.ClassLevels.ToArray();
        return new RoundCreature(character.With(_w => {
            _w.Enabled = true;
            _w.Status = CreatureStatus.Okay;
            _w.Items = items;
            _w.Money = new Money(0, 0, 0);
            _w.HitPoints = character.HitPoints.With(_w => { _w.Current = (byte)hitPoints; _w.Maximum = (byte)Math.Max(hitPoints, 20); });
            _w.Appearance = character.Appearance.With(_w => { _w.IconDimensions = iconDimensions; });
            _w.Progression = character.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.Combat = character.Combat.With(_w => {
                _w.Side = side;
                _w.ClassMask = 0xFF;
                _w.AdjustedThac0 = thac0;
                _w.BaseThac0 = thac0;
                _w.FrontArmorClass = shownArmorClass;
                _w.RearArmorClass = shownArmorClass;
                _w.BaseArmorClass = shownArmorClass;
                _w.BaseMovement = 12;
                _w.Unarmed = [new AttackProfile(1, 1, 2, 0), new AttackProfile(0, 0, 0, 0)];
                _w.Current = [new AttackProfile(1, 1, 8, 2), new AttackProfile(0, 1, 6, 0)];
             });
         }))
        {
            X = x,
            Y = y,
            IconSize = 1,
            Facing = GridDirection.North,
            AttacksLeft1 = 1,
            AttackForm = 1,
        };
    }

    private static RoundCreature Thief5(RoundCreature creature)
    {
        var levels = creature.Character.Progression.ClassLevels.ToArray();
        levels[Thief] = 5;
        creature.Character = creature.Character.With(_w => {
            _w.Progression = creature.Character.Progression.With(_w => { _w.ClassLevels = levels; });
         });
        return creature;
    }

    internal sealed class Services : IAttackServices
    {
        public List<string> Log { get; } = [];
        public bool Visible { get; set; } = true;
        public sbyte PartyThac0Modifier { get; set; }
        public sbyte MonsterThac0Modifier { get; set; }
        public List<RoundCreature?> CurrentAtTrigger { get; } = [];

        public void TriggerEffects(RoundCreature creature, int condition)
        {
            Log.Add($"trigger {condition}");
            CurrentAtTrigger.Add(Current);
        }
        public RoundCreature? Current { get; private set; }

        public RoundCreature? SetCurrentCreature(RoundCreature? creature)
        {
            var previous = Current;
            Current = creature;
            return previous;
        }

        public void RemoveInvisibility(RoundCreature creature) => Log.Add("invisible");
        public void RemoveEffectsAtZeroHitPoints(RoundCreature creature) => Log.Add("hp0 effects");
        // cbtacts.pas:372: "lost a spell" comes before the spell is dropped.
        public void SpellLost(RoundCreature defender) => Log.Add("lost a spell");

        public void RemoveSpell(RoundCreature creature, byte spell) => Log.Add($"spell {spell}");
        public void TeamMemberDown(int side) => Log.Add($"team {side}");
        public bool IconVisible(RoundCreature creature) => Visible;
        public void CreatureDowned(RoundCreature creature) => Log.Add("downed");
        public void AnimateMissile(RoundCreature attacker, RoundCreature defender, Item weapon) => Log.Add($"missile {weapon.Type}");
        public void ShowAttack(RoundCreature attacker, RoundCreature defender, int manner, byte shownDamage, bool hit) =>
            Log.Add($"show {manner} {shownDamage} {hit}");
    }

    private static (AttackResolver Resolver, Services Services, CombatState State) Resolver(
        RoundCreature[] creatures,
        int[]? rolls = null)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var state = new CombatState(arena, [], [], [], []) { InCombat = true, RoundNumber = 3 };
        var random = new CombatRollsTests.Scripted(rolls ?? [10]);
        var services = new Services();
        var finder = new TargetFinder(arena, creatures, random, new NoTargetVeto());
        return (new AttackResolver(state, finder, Table(), 0, random, services), services, state);
    }

    [Theory]
    [InlineData(0, -1, 0)]
    [InlineData(1, -1, 1)]
    [InlineData(1, 0, 2)]
    [InlineData(1, 1, 3)]
    [InlineData(0, 1, 4)]
    [InlineData(-1, 1, 5)]
    [InlineData(-1, 0, 6)]
    [InlineData(-1, -1, 7)]
    [InlineData(0, 0, 0)]
    public void DirTowardTargetFindsTheCone(int dx, int dy, int expected) =>
        Assert.Equal(expected, CombatDirections.DirTowardTarget(10, 10, 10 + dx, 10 + dy));

    [Fact]
    public void NoteAttackDirectionCountsTheAttackAndItsAngle()
    {
        var defender = At(1, 10);
        defender.Facing = GridDirection.North;

        AttackFacing.Note(At(0, 12), defender);
        Assert.Equal(1, defender.AttacksTaken);
        Assert.Equal(2, defender.AttackAngles);

        // From the west the turn is 6, which counts as 8 - 6 = 2 more.
        AttackFacing.Note(At(0, 8), defender);
        Assert.Equal(4, defender.AttackAngles);
    }

    [Fact]
    public void AHitDealsTheWeaponsDamage()
    {
        var attacker = At(0, 10);
        var defender = At(1, 11);
        var (resolver, services, _) = Resolver([attacker, defender], rolls: [15, 5]);

        var done = resolver.RollAttacks(attacker, defender, false);

        // 5 on the die plus the modifier 2; the target is 60 - 50 = 10 and 15 + 20 reaches it.
        Assert.Equal(20 - 7, defender.Character.HitPoints.Current);
        Assert.True(done);
        Assert.Equal(0, attacker.AttacksLeft1);
        Assert.Equal(0, attacker.Initiative);
        Assert.True(attacker.Attacked);
        Assert.Equal(1, resolver.LastOutcome.PrimaryHits);
        Assert.Contains("show 0 7 True", services.Log);
    }

    [Fact]

    public void ANaturalOneMissesAndATwentyHits()
    {
        var attacker = At(0, 10, thac0: 0);
        var defender = At(1, 11, shownArmorClass: -30);
        var (resolver, services, _) = Resolver([attacker, defender], rolls: [1]);
        resolver.RollAttacks(attacker, defender, false);
        Assert.Equal(20, defender.Character.HitPoints.Current);
        Assert.Contains("show 0 0 False", services.Log);

        var second = At(0, 10, thac0: 0);
        var target = At(1, 11, shownArmorClass: -30);
        var (hitting, _, _) = Resolver([second, target], rolls: [20, 3]);
        hitting.RollAttacks(second, target, false);
        Assert.Equal(20 - 5, target.Character.HitPoints.Current);
    }

    [Theory]
    [InlineData(10, -2, 18, true)]
    [InlineData(10, -2, 19, false)]
    public void TheRollPlusThac0AndTheZoneModifierMustReachTheTarget(int roll, int modifier, byte target, bool hit)
    {
        var attacker = At(0, 10, thac0: 10);
        var defender = At(1, 11);
        var (resolver, services, state) = Resolver([attacker, defender], rolls: [roll]);
        services.PartyThac0Modifier = (sbyte)modifier;

        Assert.Equal(hit, resolver.AttackRoll(attacker, defender, target));
        Assert.Equal(roll, state.CurrentAttackRoll);
        Assert.Contains("trigger 10", services.Log);
        Assert.Contains("trigger 16", services.Log);
    }

    [Fact]
    public void AMonsterTakesTheMonsterModifier()
    {
        var attacker = At(1, 10, thac0: 10);
        var defender = At(0, 11);
        var (resolver, services, _) = Resolver([attacker, defender], rolls: [10]);
        services.PartyThac0Modifier = -50;
        services.MonsterThac0Modifier = 3;

        Assert.True(resolver.AttackRoll(attacker, defender, 23));
        Assert.False(resolver.AttackRoll(attacker, defender, 24));
    }

    [Fact]
    public void EachAttackLeftIsRolledSecondFormFirst()
    {
        var attacker = At(0, 10);
        attacker.AttackForm = 2;
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 1;
        var defender = At(1, 11, hitPoints: 100);
        var (resolver, _, _) = Resolver([attacker, defender], rolls: [15, 3]);

        var done = resolver.RollAttacks(attacker, defender, false);

        Assert.True(done);
        Assert.Equal(1, resolver.LastOutcome.PrimaryAttacks);
        Assert.Equal(1, resolver.LastOutcome.SecondaryAttacks);
        Assert.Equal(1, attacker.AttackForm);
    }

    [Fact]
    public void ADefenderThatFallsStopsTheAttacksAndLeavesTheRest()
    {
        var attacker = At(0, 10);
        attacker.AttacksLeft1 = 2;
        var defender = At(1, 11, hitPoints: 3);
        var (resolver, services, _) = Resolver([attacker, defender], rolls: [15, 5]);

        var done = resolver.RollAttacks(attacker, defender, false);

        Assert.False(defender.Character.Enabled);
        Assert.False(done);
        Assert.Equal(1, attacker.AttacksLeft1);
        Assert.Contains("downed", services.Log);
        Assert.Contains("team 1", services.Log);
    }

    [Fact]
    public void AHelplessDefenderIsSlain()
    {
        var attacker = At(0, 10);
        attacker.AttackForm = 1;
        var defender = At(1, 11);
        defender.Character = defender.Character.With(_w => { _w.Effects = [new Effect(31, 5, 0, 0)]; });
        var (resolver, services, _) = Resolver([attacker, defender]);

        var done = resolver.RollAttacks(attacker, defender, false);

        Assert.True(done);
        Assert.False(defender.Character.Enabled);
        Assert.Equal(0, attacker.AttacksLeft1);
        Assert.Contains("show 3 1 True", services.Log);
        Assert.Contains("invisible", services.Log);
    }

    [Fact]
    public void ALargeDefenderTakesTheLargeDamageOfTheWeapon()
    {
        var sword = It(Sword);
        var attacker = At(0, 10, items: sword);
        var defender = At(1, 11, iconDimensions: 2);
        var (resolver, _, _) = Resolver([attacker, defender], rolls: [15, 4]);

        resolver.RollAttacks(attacker, defender, false);

        var current = attacker.Character.Combat.Current[0];
        Assert.Equal(2, current.Rolls);
        Assert.Equal(4, current.Dice);
        // The modifier 2 less the small 0 plus the large 1.
        Assert.Equal(3, current.Modifier);
    }

    // Lines 834-842: attacked more than once, from the way it faces and from wide angles, the rear class counts. Here the
    // stored classes are 50 in front and 48 behind (RecalcStats takes 2 off the rear), and the attack makes 9 + 40 = 49.
    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void AttackedFromSeveralSidesTheRearArmorClassCounts(byte angles, bool hits)
    {
        var attacker = At(0, 10, thac0: 40);
        var defender = At(1, 11, shownArmorClass: 10);
        defender.AttacksTaken = 2;
        defender.AttackAngles = angles;
        defender.Facing = GridDirection.East;
        var (resolver, _, _) = Resolver([attacker, defender], rolls: [9, 1]);

        resolver.RollAttacks(attacker, defender, false);

        Assert.Equal(hits ? 1 : 0, resolver.LastOutcome.PrimaryHits);
    }

    [Fact]
    public void ARangedWeaponAddsToTheArmorClassByDistance()
    {
        var bow = It(Bow);
        var attacker = At(0, 10, items: [bow, It(Arrows)]);
        var (resolver, _, _) = Resolver([attacker, At(1, 14), At(1, 18)]);
        var near = At(1, 14);
        var far = At(1, 18);
        var (measure, _, _) = Resolver([attacker, near, far]);

        // The bow's band is (9 - 1) div 3 = 2: four squares away is 2 over once, eight squares is over twice.
        Assert.Equal(12, measure.ApplyRangePenalty(attacker, near, 10));
        Assert.Equal(15, measure.ApplyRangePenalty(attacker, far, 10));
        _ = resolver;
    }

    [Fact]
    public void MeleeAddsNothing()
    {
        var attacker = At(0, 10);
        var far = At(1, 14);
        var (resolver, _, _) = Resolver([attacker, far]);

        Assert.Equal(10, resolver.ApplyRangePenalty(attacker, far, 10));
    }

    [Fact]
    public void AThiefBehindAFlankedDefenderBackstabs()
    {
        var attacker = Thief5(At(0, 10));
        var defender = At(1, 11);
        defender.AttacksTaken = 2;
        defender.Facing = GridDirection.East;
        var (resolver, _, _) = Resolver([attacker, defender]);

        Assert.True(resolver.IsBackstab(attacker, defender));

        defender.Facing = GridDirection.West;
        Assert.False(resolver.IsBackstab(attacker, defender));
        defender.Facing = GridDirection.East;
        defender.AttacksTaken = 1;
        Assert.False(resolver.IsBackstab(attacker, defender));
        defender.AttacksTaken = 2;
        Assert.False(resolver.IsBackstab(At(0, 10), defender));
    }

    [Fact]
    public void ABackstabMultipliesTheDamage()
    {
        var attacker = Thief5(At(0, 10));
        attacker.Character = attacker.Character.With(_w => {
            _w.Combat = attacker.Character.Combat.With(_w => { _w.Current = [new AttackProfile(1, 1, 8, 0), new AttackProfile(0, 1, 6, 0)]; });
         });
        var defender = At(1, 11);
        defender.AttacksTaken = 2;
        defender.Facing = GridDirection.East;
        var (resolver, services, _) = Resolver([attacker, defender], rolls: [4]);

        resolver.CalcWeaponDamage(attacker, defender, 1);

        // (5 - 1) div 2 div 2 + 2 = 3.
        Assert.Equal(12, resolver.CurrentDamage);
        Assert.Contains("trigger 4", services.Log);
        Assert.Contains("trigger 5", services.Log);
    }

    [Fact]
    public void DamageIsNeverBelowZero()
    {
        var attacker = At(0, 10);
        attacker.Character = attacker.Character.With(_w => {
            _w.Combat = attacker.Character.Combat.With(_w => { _w.Current = [new AttackProfile(1, 1, 4, -9), new AttackProfile(0, 1, 6, 0)]; });
         });
        var (resolver, _, _) = Resolver([attacker, At(1, 11)], rolls: [2]);

        resolver.CalcWeaponDamage(attacker, At(1, 11), 1);

        Assert.Equal(0, resolver.CurrentDamage);
    }

    [Fact]
    public void DamageToACastingDefenderLosesTheSpell()
    {
        var defender = At(1, 11);
        defender.SpellCast = 5;
        defender.CanCast = true;
        var (resolver, services, _) = Resolver([At(0, 10), defender]);

        resolver.ProcessAttackResult(At(0, 10), defender, 0, 3, 3, true);

        Assert.Contains("spell 5", services.Log);
        Assert.Contains("lost a spell", services.Log);
        Assert.Equal(0, defender.SpellCast);
        Assert.False(defender.CanCast);
    }

    [Fact]
    public void ADefenderPastItsHitPointsGoesDyingWithTurnsToLive()
    {
        var defender = At(1, 11, hitPoints: 1);
        var (resolver, services, _) = Resolver([At(0, 10), defender]);

        resolver.ProcessAttackResult(At(0, 10), defender, 0, 4, 4, true);

        Assert.Equal(CreatureStatus.Dying, defender.Character.Status);
        Assert.Equal(3, defender.DyingTurns);
        Assert.False(defender.Character.Enabled);
        Assert.Equal(0, defender.Initiative);
        Assert.Equal(["show 0 4 True", "team 1", "hp0 effects", "trigger 13", "downed"], services.Log);
    }

    [Fact]
    public void ADefenderTenPastItsHitPointsIsDead()
    {
        var defender = At(1, 11, hitPoints: 1);
        var (resolver, _, _) = Resolver([At(0, 10), defender]);

        resolver.ProcessAttackResult(At(0, 10), defender, 0, 12, 12, true);

        Assert.Equal(CreatureStatus.Dead, defender.Character.Status);
    }

    [Fact]
    public void AttackingTurnsTheDefenderToFaceTheAttacker()
    {
        var attacker = At(0, 10);
        var defender = At(1, 11);
        var (resolver, _, state) = Resolver([attacker, defender], rolls: [15, 3]);

        var done = resolver.MakeAttack(attacker, defender, false, null);

        Assert.Equal(GridDirection.West, defender.Facing);
        Assert.Equal(GridDirection.East, attacker.Facing);
        Assert.Same(defender, attacker.Target);
        Assert.Equal(18, state.RoundLimit);
        Assert.True(done);
    }

    [Fact]
    public void AnAttackFromBehindLeavesTheDefendersFacing()
    {
        var attacker = At(0, 10);
        var defender = At(1, 11);
        defender.Facing = GridDirection.South;
        var (resolver, _, _) = Resolver([attacker, defender], rolls: [15, 3]);

        resolver.MakeAttack(attacker, defender, true, null);

        Assert.Equal(GridDirection.South, defender.Facing);
    }

    [Fact]
    public void ADefenderOutOfViewIsTurnedAwayWhenAttackedFirst()
    {
        var attacker = At(0, 10);
        var defender = At(1, 11);
        var (resolver, services, _) = Resolver([attacker, defender], rolls: [15, 3]);
        services.Visible = false;

        resolver.MakeAttack(attacker, defender, false, null);

        // Facing the way the attacker lies, plus 4: it is not drawn, so it is not turned to face it (lines 899-902, 906).
        Assert.Equal(GridDirection.East, defender.Facing);
    }

    [Fact]
    public void AttackingWithNoAttacksLeftEndsTheTurnWithoutRolling()
    {
        var attacker = At(0, 10);
        attacker.AttacksLeft1 = 0;
        var defender = At(1, 11);
        var (resolver, _, _) = Resolver([attacker, defender]);

        Assert.True(resolver.MakeAttack(attacker, defender, false, null));
        Assert.Equal(20, defender.Character.HitPoints.Current);
        Assert.False(attacker.Attacked);
    }

    [Fact]
    public void AThrownWeaponUsedUpDropsToTheTreasure()
    {
        var spear = It(Spear, quantity: 1);
        var attacker = At(0, 10, items: spear);
        var defender = At(1, 13);
        var (resolver, services, state) = Resolver([attacker, defender], rolls: [15, 3]);

        resolver.MakeAttack(attacker, defender, false, attacker.Character.Items[0]);

        Assert.Empty(attacker.Character.Items);
        Assert.Single(state.Treasure.Items);
        Assert.False(state.Treasure.Items[0].Equipped);
        Assert.Contains("missile 4", services.Log);
    }

    [Fact]
    public void AThrownWeaponWithAmmunitionLeftLosesOnlyWhatWasThrown()
    {
        var spear = It(Spear, quantity: 3);
        var attacker = At(0, 10, items: spear);
        var defender = At(1, 13, hitPoints: 100);
        var (resolver, _, state) = Resolver([attacker, defender], rolls: [15, 3]);

        resolver.MakeAttack(attacker, defender, false, attacker.Character.Items[0]);

        Assert.Equal(2, attacker.Character.Items[0].Quantity);
        Assert.Empty(state.Treasure.Items);
    }

    // DECIDED (user, 2026-12-26): the hammer comes back after a throw; the source (cbtacts.pas:927-956) removes it.
    [Fact]
    public void AThrownSpiritualHammerStaysReadied()
    {
        var hammer = It(Spear, quantity: 1, effect: 23);
        var attacker = At(0, 10, items: hammer);
        var (resolver, _, state) = Resolver([attacker, At(1, 13)], rolls: [15, 3]);

        resolver.MakeAttack(attacker, attacker.Target ?? At(1, 13), false, attacker.Character.Items[0]);

        Assert.True(Assert.Single(attacker.Character.Items).Equipped);
        Assert.Empty(state.Treasure.Items);
    }

    [Fact]
    public void TheTreasureGoesAfterTheOneDroppedLast()
    {
        var pile = new TreasurePile();
        var first = It(Spear);
        var second = It(Sword);
        var third = It(Bow);

        pile.Drop(first);
        pile.Drop(second);
        pile.Drop(third);

        Assert.Equal([first, second, third], pile.Items);
        Assert.Same(third, pile.Previous);
    }

    [Fact]
    public void TheAttackerIsTheCurrentCharacterOnlyWhileItsAttacksAreRolled()
    {
        // cbtacts.pas:923, 951.
        var attacker = At(0, 10);
        var defender = At(1, 11);
        attacker.AttacksLeft1 = 1;
        var (resolver, services, _) = Resolver([attacker, defender], rolls: [15, 5]);

        resolver.MakeAttack(attacker, defender, false, null);

        Assert.Null(services.Current);
        Assert.Contains("trigger 10", services.Log);
        Assert.All(services.CurrentAtTrigger, current => Assert.Same(attacker, current));
    }
}
