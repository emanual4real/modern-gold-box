using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtacts.pas (DKK): SelectSpellTarget 995, SelectCombatTargets 1053, CastSpellCombat 1187, CheckAttackAlly 1382,
// AimAreaSpell 2063; combat.pas CombatMain for the turn order; gdconsts.pas:250 areaHalfWidths; the spell table (gdconsts.pas:1656).
public sealed class CombatSpellActionsTests
{
    private sealed record Rig(
        CombatSpellActions Actions, EffectEngine Engine, SpellCaster Caster, RoundCreature Self, RoundCreature Foe1, RoundCreature Foe2, RoundCreature Friend);

    private static Rig Setup(int roll = 3)
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        self.Y = 10;
        self.Character = self.Character.With(_w => {
            _w.Progression = self.Character.Progression.With(_w => { _w.ClassLevels = [5, 0, 0, 0, 0, 5, 0, 0]; });
         });
        var foe1 = ResistanceEffectTests.Creature(1, 7);
        foe1.Y = 10;
        var foe2 = ResistanceEffectTests.Creature(1, 8);
        foe2.Y = 10;
        var friend = ResistanceEffectTests.Creature(0, 5);
        friend.Y = 14;
        foreach (var foe in new[] { foe1, foe2 })
        {
            foe.Character = foe.Character.With(_w => { _w.Progression = foe.Character.Progression.With(_w => { _w.HighestLevel = 2; }); });
        }

        var creatures = new[] { self, foe1, foe2, friend };
        var engine = ResistanceEffectTests.Engine(true, roll, creatures);
        engine.State.CurrentCreature = self;
        var arena = engine.Combat.Arena;
        var random = new CombatRollsTests.Scripted([1]);
        var finder = new TargetFinder(arena, creatures, random, new NoTargetVeto());
        var shapes = new SpellShapes(
            arena,
            (x, y) => (byte)(Array.FindIndex(creatures, c => c.X == x && c.Y == y) + 1),
            (x, y, range) => [.. creatures.Select((c, i) => (c, i)).Where(p => Math.Abs(p.c.X - x) <= range && Math.Abs(p.c.Y - y) <= range)
                .Select(p => (byte)(p.i + 1))]);
        var caster = new SpellCaster(engine, (_, _) => true, _ => false) { Shapes = shapes, InDungeon = true };
        caster.InitSpellFns();
        var rating = new SpellRating(finder, spell => SpellRules.CalcSpellRange(spell, engine.Services.CasterLevel(spell), false), () => self);
        return new(new CombatSpellActions(engine, caster, rating, finder, shapes, random), engine, caster, self, foe1, foe2, friend);
    }

    private static byte SpellWhere(Func<SpellInfo, bool> match) =>
        (byte)Enumerable.Range(1, SpellTable.Count).First(id => match(SpellTable.Get((byte)id)!.Value));

    [Fact]
    public void ASelfSpellTargetsTheCaster()
    {
        var rig = Setup();
        var spell = SpellWhere(row => (row.Targeting & 0x0F) == 0 && row.CombatOk != 0);
        Assert.True(rig.Actions.SelectCombatTargets(spell, true));
        Assert.Same(rig.Self, Assert.Single(rig.Engine.State.SpellTargets));
        Assert.Equal(0, rig.Engine.State.AreaSpellActive);
    }

    [Fact]
    public void ASingleTargetSpellTakesTheNearestEnemyForTheComputer()
    {
        var rig = Setup();
        Assert.True(rig.Actions.SelectCombatTargets(15, true)); // Magic Missile
        Assert.Same(rig.Foe1, Assert.Single(rig.Engine.State.SpellTargets));
        Assert.Equal((7, 10), (rig.Engine.State.TargetX, rig.Engine.State.TargetY));
    }

    [Fact]
    public void ASingleTargetSpellFailsWhenNothingIsInRange()
    {
        var rig = Setup();
        rig.Foe1.X = 45;
        rig.Foe2.X = 46;
        Assert.False(rig.Actions.SelectCombatTargets(15, true));
        Assert.Empty(rig.Engine.State.SpellTargets);
    }

    [Fact]
    public void AMultiTargetSpellTakesSeveralDistinctEnemies()
    {
        var rig = Setup();
        // Hold Person (23): targeting 6, so (6 & 3) + 1 = 3 picks; the computer runs out of new targets and ends.
        Assert.True(rig.Actions.SelectCombatTargets(23, true));
        Assert.DoesNotContain(rig.Self, rig.Engine.State.SpellTargets);
        Assert.Equal(rig.Engine.State.SpellTargets.Count, rig.Engine.State.SpellTargets.Distinct().Count());
    }

    [Fact]
    public void ThePoolSpellFaerieFireStopsOnceTheSizesPassTheCasterLevel()
    {
        var rig = Setup();
        Assert.True(rig.Actions.SelectCombatTargets(79, true));
        Assert.NotEmpty(rig.Engine.State.SpellTargets);
        Assert.Equal(rig.Engine.State.SpellTargets.Count, rig.Engine.State.SpellTargets.Distinct().Count());
    }

    [Fact]
    public void AnAreaSpellAimsAtTheBestCellAndTakesEveryoneAroundIt()
    {
        var rig = Setup();
        Assert.True(rig.Actions.SelectCombatTargets(21, true)); // Sleep: targeting 9, an area
        Assert.Equal(1, rig.Engine.State.AreaSpellActive);
        Assert.Contains(rig.Foe1, rig.Engine.State.SpellTargets);
        Assert.Contains(rig.Foe2, rig.Engine.State.SpellTargets);
    }

    [Fact]
    public void AnAreaSpellWithNoGoodCellIsRefused()
    {
        var rig = Setup();
        rig.Foe1.Character = rig.Foe1.Character.With(_w => { _w.Enabled = false; });
        rig.Foe2.Character = rig.Foe2.Character.With(_w => { _w.Enabled = false; });
        Assert.False(rig.Actions.AimAreaSpell(21).HasValue);
        Assert.False(rig.Actions.SelectCombatTargets(21, true));
    }

    [Fact]
    public void APlayersAimGoesThroughTheAimMenu()
    {
        var rig = Setup();
        byte asked = 0;
        rig.Actions.ManualAim = (spell, ground) =>
        {
            asked = spell;
            return new AimResult(rig.Foe2, rig.Foe2.X, rig.Foe2.Y);
        };
        var result = rig.Actions.SelectSpellTarget(15, false, false);
        Assert.Equal(15, asked);
        Assert.Same(rig.Foe2, result!.Value.Target);
        Assert.Same(rig.Foe2, rig.Self.Target);
        Assert.Equal((8, 10), (rig.Engine.State.TargetX, rig.Engine.State.TargetY));
    }

    [Fact]
    public void ACampOnlySpellIsNotCastInCombat()
    {
        var rig = Setup();
        var spell = SpellWhere(row => row.CombatOk == 0);
        Assert.False(rig.Actions.CastSpellCombat(spell, true));
        Assert.Equal(0, rig.Self.SpellCast);
    }

    [Fact]
    public void AQuickSpellIsCastAtOnceAndEndsTheCastersActions()
    {
        var rig = Setup();
        rig.Self.Initiative = 9;
        var spell = SpellWhere(row => row.CombatOk != 0 && row.CastingTime < 3 && row.Targeting == 4 && row.Hostile != 0);
        Assert.True(rig.Actions.CastSpellCombat(spell, true));
        Assert.Equal(0, rig.Self.Initiative); // EndActions
        Assert.Equal(0, rig.Self.SpellCast);
    }

    [Fact]
    public void ASlowSpellIsBegunWithALowerInitiativeAndALaterPlace()
    {
        var rig = Setup();
        rig.Self.Initiative = 9;
        var delayed = 0;
        rig.Actions.DelayTurn = creature => { Assert.Same(rig.Self, creature); delayed++; };
        Assert.True(rig.Actions.CastSpellCombat(47, true)); // Fireball: casting time 3 gives 1
        Assert.Equal(47, rig.Self.SpellCast);
        Assert.Equal(8, rig.Self.Initiative);
        Assert.Equal(1, delayed);
    }

    [Fact]
    public void ASlowSpellNeverDropsTheInitiativeBelowOne()
    {
        var rig = Setup();
        rig.Self.Initiative = 1;
        rig.Actions.CastSpellCombat(47, true);
        Assert.Equal(1, rig.Self.Initiative);
    }

    [Fact]
    public void ThePlayerPicksTheSpellWhenNoneIsGiven()
    {
        var rig = Setup();
        rig.Self.Initiative = 9;
        rig.Actions.ChooseSpell = () => 47;
        Assert.True(rig.Actions.CastSpellCombat(0, true));
        Assert.Equal(47, rig.Self.SpellCast);
        rig.Actions.ChooseSpell = () => 0;
        Assert.False(rig.Actions.CastSpellCombat(0, true));
    }

    [Fact]
    public void AttackingAnEnemyOrAnyAttackByAQuickFighterNeedsNoQuestion()
    {
        var rig = Setup();
        rig.Actions.ConfirmAttackAlly = () => throw new InvalidOperationException("asked");
        Assert.True(rig.Actions.CheckAttackAlly(rig.Self, rig.Foe1));
        rig.Self.Character = rig.Self.Character.With(_w => { _w.Combat = rig.Self.Character.Combat.With(_w => { _w.QuickFight = 1; }); });
        Assert.True(rig.Actions.CheckAttackAlly(rig.Self, rig.Friend));
    }

    [Fact]
    public void AttackingAnAllyAsksAndANoLeavesItAlone()
    {
        var rig = Setup();
        rig.Actions.ConfirmAttackAlly = () => false;
        Assert.False(rig.Actions.CheckAttackAlly(rig.Self, rig.Friend));
        Assert.False(rig.Engine.Combat.AttackedAlly);
        rig.Actions.ConfirmAttackAlly = () => true;
        Assert.True(rig.Actions.CheckAttackAlly(rig.Self, rig.Friend));
        Assert.True(rig.Engine.Combat.AttackedAlly);
    }
}
