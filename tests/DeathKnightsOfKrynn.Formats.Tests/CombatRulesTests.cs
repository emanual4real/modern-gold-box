using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combat.pas (DKK): AgingDeaths 123, MeleeAttack 551, ClearTarget 591, MoveMenu's UndoMove 474; cbtacts.pas
// VictoryCheat 1890.
public sealed class CombatRulesTests
{
    private static RoundCreature Member(Race race, ushort age, sbyte side = 0)
    {
        var member = ResistanceEffectTests.Creature(side, 5, race);
        member.Character = member.Character.With(_w => { _w.Identity = member.Character.Identity.With(_w => { _w.Age = age; }); _w.Status = CreatureStatus.Okay; });
        return member;
    }

    private static IReadOnlyList<Krynn.Core.Combat.AgeEvent<RoundCreature>> Age(RoundCreature[] creatures, out List<RoundCreature> killed)
    {
        var dead = new List<RoundCreature>();
        killed = dead;
        return CombatRules.AgingDeaths(creatures, _ => false, (creature, status) =>
        {
            Assert.Equal(CreatureStatus.Gone, status);
            dead.Add(creature);
            creature.Character = creature.Character.With(_w => { _w.Status = status; _w.Enabled = false; });
        });
    }

    [Theory]
    [InlineData(Race.Human, 110, false, false)]
    [InlineData(Race.Human, 111, true, false)]
    [InlineData(Race.Human, 120, true, false)]
    [InlineData(Race.Human, 121, false, true)]
    [InlineData(Race.HalfElf, 316, true, false)]
    [InlineData(Race.HalfElf, 326, false, true)]
    [InlineData(Race.HillDwarf, 516, true, false)]
    [InlineData(Race.MountainDwarf, 526, false, true)]
    [InlineData(Race.Kender, 190, true, false)]
    [InlineData(Race.Kender, 200, false, true)]
    [InlineData(Race.SilvanestiElf, 1591, true, false)]
    [InlineData(Race.QualinestiElf, 1601, false, true)]
    [InlineData(Race.Monster, 5000, false, false)]
    public void AMemberNearOrPastItsRacesLimitIsWarnedOrDies(Race race, ushort age, bool warned, bool died)
    {
        var member = Member(race, age);
        var events = Age([member], out var killed);
        Assert.Equal(warned, events.Any(e => !e.Died));
        Assert.Equal(died, events.Any(e => e.Died));
        Assert.Equal(died ? [member] : [], killed);
    }

    [Fact]
    public void ADeathCountsTheMembersStillStandingAsWitnesses()
    {
        var old = Member(Race.Human, 130);
        var friend = Member(Race.Human, 30);
        var other = Member(Race.Human, 31);
        var foe = Member(Race.Human, 30, side: 1);
        var events = Age([old, friend, other, foe], out _);
        var death = Assert.Single(events);
        Assert.Equal(2, death.Witnesses);
        Assert.Same(other, death.Witness);
    }

    [Fact]
    public void TheWitnessCountIsNeverResetBetweenDeaths()
    {
        var first = Member(Race.Human, 130);
        var second = Member(Race.Human, 131);
        var friend = Member(Race.Human, 30);
        var events = Age([first, second, friend], out _);
        // first dies: second (still Okay) and friend are counted, 2. Then second dies: friend counted again, 3.
        Assert.Equal([2, 3], events.Select(e => e.Witnesses).ToArray());
    }

    [Fact]
    public void ADeadOrNotOnTheRosterMemberIsSkipped()
    {
        var dead = Member(Race.Human, 130);
        dead.Character = dead.Character.With(_w => { _w.Status = CreatureStatus.Dead; });
        var ally = Member(Race.Human, 130);
        var events = CombatRules.AgingDeaths([dead, ally], creature => ReferenceEquals(creature, ally), (_, _) => Assert.Fail("killed"));
        Assert.Empty(events);
    }

    [Fact]
    public void ClearTargetPutsTheCreatureOnQuickFightAndDropsAnAllyAsTarget()
    {
        var a = ResistanceEffectTests.Creature(0, 5);
        var ally = ResistanceEffectTests.Creature(0, 6);
        var foe = ResistanceEffectTests.Creature(1, 7);
        a.Target = ally;
        CombatRules.ClearTarget(a);
        Assert.Equal(1, a.Character.Combat.QuickFight);
        Assert.Null(a.Target);
        a.Target = foe;
        CombatRules.ClearTarget(a);
        Assert.Same(foe, a.Target);
    }

    [Fact]
    public void VictoryCheatNeedsThePasswordThenRemovesEveryEnemy()
    {
        var party = ResistanceEffectTests.Creature(0, 5);
        var foe = ResistanceEffectTests.Creature(1, 7);
        party.Initiative = 5;
        foe.Initiative = 5;
        Assert.False(CombatRules.VictoryCheat([party, foe], false));
        Assert.True(foe.Character.Enabled);
        Assert.True(CombatRules.VictoryCheat([party, foe], true));
        Assert.False(foe.Character.Enabled);
        Assert.Equal(CreatureStatus.Dead, foe.Character.Status);
        Assert.Equal(0, foe.IconSize);
        Assert.True(party.Character.Enabled);
        Assert.Equal(0, party.Initiative);
        Assert.Equal(0, foe.Initiative);
    }

    [Fact]
    public void UndoMoveRestoresMovementFacingAndCell()
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        self.Y = 10;
        self.Movement = 12;
        self.Facing = GridDirection.East;
        var creatures = new[] { self };
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var state = new CombatState(arena, [], [], [], []) { InCombat = true };
        var services = new FightAiServices(creatures, state, ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));
        var start = CombatRules.BeginMove(self);
        self.X = 6;
        self.Movement = 4;
        self.Facing = GridDirection.South;
        Assert.False(CombatRules.UndoMove(self, start, services.Map));
        Assert.Equal((5, 10, 12, GridDirection.East), (self.X, self.Y, (int)self.Movement, self.Facing));
    }

    [Fact]
    public void UndoMoveReportsDoneWhenTheOldCellCannotBeTaken()
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        self.Y = 10;
        var creatures = new[] { self };
        var arena = new CombatArena(Enumerable.Repeat((byte)1, CombatArena.Width * CombatArena.Height).ToArray()); // walls
        var state = new CombatState(arena, [], [], [], []) { InCombat = true };
        var services = new FightAiServices(creatures, state, ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));
        Assert.True(CombatRules.UndoMove(self, CombatRules.BeginMove(self), services.Map));
    }

    private static (CombatSpellActions Spells, CombatSpecialActions Special, AttackResolver Attacks, AttackResolverTests.Services Services) MeleeRig(
        RoundCreature[] creatures)
    {
        var engine = ResistanceEffectTests.Engine(true, 3, creatures);
        var arena = engine.Combat.Arena;
        var random = new CombatRollsTests.Scripted([10]);
        var finder = new TargetFinder(arena, creatures, random, new NoTargetVeto());
        var services = new AttackResolverTests.Services();
        var attacks = new AttackResolver(new CombatState(arena, [], [], [], []) { InCombat = true, RoundNumber = 3 }, finder, AttackResolverTests.Table(), 0, random, services);
        var shapes = new SpellShapes(arena, (_, _) => 0, (_, _, _) => []);
        var caster = new SpellCaster(engine, (_, _) => true, _ => false);
        var rating = new SpellRating(finder, _ => 1, () => creatures[0]);
        return (new CombatSpellActions(engine, caster, rating, finder, shapes, random), new CombatSpecialActions(finder, attacks, random), attacks, services);
    }

    [Fact]
    public void MeleeAttackIsRefusedWithARangedWeaponThatCannotBeThrown()
    {
        var archer = AttackResolverTests.At(0, 5, 10, items: AttackResolverTests.It(3));
        var foe = AttackResolverTests.At(1, 6, 10);
        var (spells, special, attacks, services) = MeleeRig([archer, foe]);
        Assert.Null(CombatRules.MeleeAttack(archer, foe, AttackResolverTests.Table(), spells, special, attacks));
        Assert.Null(archer.Target);
        Assert.DoesNotContain(services.Log, entry => entry.StartsWith("show", StringComparison.Ordinal));
    }

    [Fact]
    public void MeleeAttackOnAnAllyNeedsConfirmationAndThenLocksTheTarget()
    {
        var fighter = AttackResolverTests.At(0, 5, 10);
        var ally = AttackResolverTests.At(0, 6, 10);
        var (spells, special, attacks, services) = MeleeRig([fighter, ally]);
        spells.ConfirmAttackAlly = () => false;
        Assert.Null(CombatRules.MeleeAttack(fighter, ally, AttackResolverTests.Table(), spells, special, attacks));
        Assert.Null(fighter.Target);
        spells.ConfirmAttackAlly = () => true;
        Assert.NotNull(CombatRules.MeleeAttack(fighter, ally, AttackResolverTests.Table(), spells, special, attacks));
        Assert.Same(ally, fighter.Target);
        Assert.Contains(services.Log, entry => entry.StartsWith("show", StringComparison.Ordinal));
    }

    [Fact]
    public void MeleeAttackOnAnEnemyAttacksWithoutAsking()
    {
        var fighter = AttackResolverTests.At(0, 5, 10);
        var foe = AttackResolverTests.At(1, 6, 10);
        var (spells, special, attacks, services) = MeleeRig([fighter, foe]);
        spells.ConfirmAttackAlly = () => throw new InvalidOperationException("asked");
        Assert.NotNull(CombatRules.MeleeAttack(fighter, foe, AttackResolverTests.Table(), spells, special, attacks));
        Assert.Same(foe, fighter.Target);
        Assert.Contains(services.Log, entry => entry.StartsWith("show", StringComparison.Ordinal));
    }
}
