using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtacts.pas (DKK): RateSpellTarget 1921, RateSpell 2024, PickSpellTarget 1005, AdvanceAimTarget 1689,
// BuildAimTargets 1718; c_spell.pas and c_effect.pas for the ids.
public sealed class SpellRatingTests
{
    private static (SpellRating Rating, RoundCreature Caster, RoundCreature Foe, RoundCreature Friend, TargetFinder Finder) Setup(int foeX = 7)
    {
        var caster = ResistanceEffectTests.Creature(0, 5);
        caster.Y = 10;
        var foe = ResistanceEffectTests.Creature(1, foeX);
        foe.Y = 10;
        foe.Character = foe.Character.With(_w => { _w.Progression = foe.Character.Progression.With(_w => { _w.HighestLevel = 3; }); });
        var friend = ResistanceEffectTests.Creature(0, 5);
        friend.Y = 14;
        var creatures = new[] { caster, foe, friend };
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var finder = new TargetFinder(arena, creatures, new CombatRollsTests.Scripted([1]), new NoTargetVeto());
        return (new SpellRating(finder, _ => 10, () => caster), caster, foe, friend, finder);
    }

    private static void Give(RoundCreature creature, byte effect) => EffectEngine.AddEffect(creature, effect, 60, 0, false);

    [Fact]
    public void ACreatureOnTheWrongTeamRatesMinusTen() =>
        Assert.Equal(-10, Setup().Rating.RateSpellTarget(Setup().Foe, 3, 0));

    [Fact]
    public void BlessRatesOneForAnAllyWithoutItAndNoEnemyNextToIt()
    {
        var (rating, _, _, friend, _) = Setup();
        Assert.Equal(1, rating.RateSpellTarget(friend, 1, 0));
        Give(friend, 1);
        Assert.Equal(0, rating.RateSpellTarget(friend, 1, 0));
    }

    [Fact]
    public void BlessRatesZeroForAnAllyWithAnEnemyAdjacent()
    {
        var (rating, caster, _, _, _) = Setup(foeX: 6);
        Assert.Equal(0, rating.RateSpellTarget(caster, 1, 0));
    }

    [Fact]
    public void CureWoundsRatesOnlyAWoundedCreature()
    {
        var (rating, _, _, friend, _) = Setup();
        friend.Character = friend.Character.With(_w => { _w.HitPoints = friend.Character.HitPoints.With(_w => { _w.Maximum = 30; _w.Current = 30; }); });
        Assert.Equal(0, rating.RateSpellTarget(friend, 3, 0));
        friend.Character = friend.Character.With(_w => { _w.HitPoints = friend.Character.HitPoints.With(_w => { _w.Current = 12; }); });
        Assert.Equal(1, rating.RateSpellTarget(friend, 3, 0));
    }

    [Fact]
    public void SleepRatesOnlyLowLevelCreaturesWithoutTheImmunityOrTheSpell()
    {
        var (rating, _, foe, _, _) = Setup();
        foe.Character = foe.Character.With(_w => { _w.Progression = foe.Character.Progression.With(_w => { _w.HighestLevel = 4; }); });
        Assert.Equal(1, rating.RateSpellTarget(foe, 21, 1));
        Give(foe, 53);
        Assert.Equal(0, rating.RateSpellTarget(foe, 21, 1));
        foe.Character = foe.Character.With(_w => { _w.Effects = []; });
        foe.Character = foe.Character.With(_w => { _w.Progression = foe.Character.Progression.With(_w => { _w.HighestLevel = 5; }); });
        Assert.Equal(0, rating.RateSpellTarget(foe, 21, 1));
    }

    [Fact]
    public void AFireSpellOnACreatureHealedByFireRatesMinusTen()
    {
        var (rating, _, foe, _, _) = Setup();
        Give(foe, 76);
        Assert.Equal(-10, rating.RateSpellTarget(foe, 47, 1));
    }

    [Fact]
    public void ASpellWithAnEffectRatesOneUntilTheCreatureHasIt()
    {
        var (rating, _, _, friend, _) = Setup();
        var effect = SpellTable.Get(2)!.Value.EffectId; // Barkskin
        Assert.Equal(1, rating.RateSpellTarget(friend, 2, 0));
        Give(friend, effect);
        Assert.Equal(0, rating.RateSpellTarget(friend, 2, 0));
    }

    [Fact]
    public void AMinorGlobeStopsLowSpellsAndAMajorGlobeStopsLevelFourAndBelow()
    {
        var (rating, _, foe, _, _) = Setup();
        foe.Character = foe.Character.With(_w => { _w.Progression = foe.Character.Progression.With(_w => { _w.HighestLevel = 1; }); });
        Give(foe, 63);
        Assert.Equal(0, rating.RateSpellTarget(foe, 21, 1)); // Sleep, level 1
        foe.Character = foe.Character.With(_w => { _w.Effects = []; });
        Give(foe, 59);
        Assert.Equal(0, rating.RateSpellTarget(foe, 21, 1));
    }

    [Fact]
    public void SpellResistanceAboveFiftyStopsEverySpell()
    {
        var (rating, _, foe, _, _) = Setup();
        Assert.Equal(1, rating.RateSpellTarget(foe, 21, 1));
        foe.Character = foe.Character.With(_w => { _w.Combat = foe.Character.Combat.With(_w => { _w.SpellResistance = 51; }); });
        Assert.Equal(0, rating.RateSpellTarget(foe, 21, 1));
    }

    [Fact]
    public void RateSpellFindsAnEnemyWithinRange()
    {
        var (rating, caster, _, _, _) = Setup();
        Assert.Equal(1, rating.RateSpell(caster, 21));
    }

    [Fact]
    public void RateSpellWithNoEnemyInRangeReturnsTheWrapped_MinusTen()
    {
        var (rating, caster, foe, _, _) = Setup();
        foe.X = 40; // beyond the range of 10
        Assert.Equal(246, rating.RateSpell(caster, 21));
    }

    [Fact]
    public void PickSpellTargetTakesTheEnemyInRangeAndRefusesAnUnsuitableOne()
    {
        var (rating, caster, foe, _, _) = Setup();
        Assert.Same(foe, rating.PickSpellTarget(caster, 21));
        foe.Character = foe.Character.With(_w => { _w.Combat = foe.Character.Combat.With(_w => { _w.SpellResistance = 90; }); });
        caster.Target = null;
        Assert.Null(rating.PickSpellTarget(caster, 21));
    }

    [Fact]
    public void TheAimListStartsAtTheCurrentTargetAndWraps()
    {
        var (_, caster, foe, _, finder) = Setup();
        caster.Target = foe;
        var list = new AimTargetList(finder);
        Assert.Same(foe, list.Build(caster));
        Assert.Contains(caster, list.Targets); // the aimer itself is always listed
        Assert.DoesNotContain(list.Targets, c => c.Character.Combat.Side == 0 && !ReferenceEquals(c, caster));
        var first = list.Advance(1);
        Assert.NotSame(foe, first);
        Assert.Same(foe, list.Advance(1));
        // cbtacts.pas:AdvanceAimTarget (DKK 1689-1716): back from the first is the last, and forward from the last the first.
        while (list.SelectedIndex > 1)
        {
            list.Advance(-1);
        }
        Assert.Same(list.Targets[^1], list.Advance(-1));
        Assert.Same(list.Targets[0], list.Advance(1));
    }

    [Fact]
    public void AnOffArenaSelectionLeavesTheSelectionOnThePreviousCreature()
    {
        var (_, caster, foe, _, finder) = Setup();
        caster.Target = caster;
        var list = new AimTargetList(finder);
        Assert.Same(caster, list.Build(caster));
        foe.X = -1;
        Assert.Same(caster, list.Advance(1));
    }
}
