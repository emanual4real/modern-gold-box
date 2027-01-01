using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from pathing.pas (DKK) BuildTargetList 241-311 and WalkLine 166-200, charhlp.pas CountTargets
// 1386-1412 and CalcDistance 1414-1428, and cbtacts.pas CanTarget 654-680 and AcquireTarget 1836-1887.
public sealed class TargetFinderTests
{
    private const byte Floor = 5;
    private const byte Wall = 1;

    private static CombatArena Arena(params (int X, int Y)[] walls)
    {
        var cells = Enumerable.Repeat(Floor, CombatArena.Width * CombatArena.Height).ToArray();
        foreach (var (x, y) in walls)
        {
            cells[y * CombatArena.Width + x] = Wall;
        }

        return new CombatArena(cells);
    }

    private static RoundCreature At(sbyte side, int x, int y = 5, bool enabled = true)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character.With(_w => {
            _w.Enabled = enabled;
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         }))
        {
            X = x,
            Y = y,
            IconSize = 1,
        };
    }

    private sealed class Veto(bool refuseTarget = false, bool refuseAttacker = false) : ITargetVeto
    {
        public RoundCreature? SeenTarget { get; private set; }
        public bool TargetRefuses(RoundCreature attacker, RoundCreature targeted) => refuseTarget;

        public bool AttackerRefuses(RoundCreature attacker)
        {
            SeenTarget = attacker.Target;
            return refuseAttacker;
        }
    }

    private static TargetFinder Finder(CombatArena arena, RoundCreature[] creatures, int[]? rolls = null, ITargetVeto? veto = null) =>
        new(arena, creatures, new CombatRollsTests.Scripted(rolls ?? [1]), veto ?? new NoTargetVeto());

    [Fact]
    public void TheTargetListIsNearestFirstAndIncludesTheSeeker()
    {
        var seeker = At(0, 10);
        var near = At(1, 12);
        var far = At(1, 15);

        var list = Finder(Arena(), [far, near, seeker]).BuildTargetList(seeker, 255);

        Assert.Equal([seeker, near, far], list.Select(entry => entry.Target));
        Assert.Equal(0, list[0].DoubledDistance);
    }

    [Fact]
    public void ACreatureOutOfTheArenaIsNotListed()
    {
        var seeker = At(0, 10);
        var gone = At(1, 12);
        gone.IconSize = 0;

        var list = Finder(Arena(), [seeker, gone]).BuildTargetList(seeker, 255);

        Assert.Equal([seeker], list.Select(entry => entry.Target));
    }

    [Fact]
    public void AWallBlocksTheLine()
    {
        var seeker = At(0, 10);
        var hidden = At(1, 14);

        var list = Finder(Arena((12, 5)), [seeker, hidden]).BuildTargetList(seeker, 255);

        Assert.DoesNotContain(list, entry => ReferenceEquals(entry.Target, hidden));
    }

    [Fact]
    public void ARangeLimitsTheList()
    {
        var seeker = At(0, 10);
        var adjacent = At(1, 11);
        var far = At(1, 14);

        var list = Finder(Arena(), [seeker, adjacent, far]).BuildTargetList(seeker, 1);

        Assert.Equal([seeker, adjacent], list.Select(entry => entry.Target));
    }

    [Fact]
    public void CountTargetsKeepsTheOtherSideOnly()
    {
        var seeker = At(0, 10);
        var friend = At(0, 11);
        var enemy = At(1, 13);
        var finder = Finder(Arena(), [seeker, friend, enemy]);

        Assert.Equal(1, finder.CountTargets(seeker, 255, sameSide: false));
        Assert.Same(enemy, finder.TargetIndices[0]);
        Assert.Equal(2, finder.CountTargets(seeker, 255, sameSide: true));
    }

    // charhlp.pas:CountTargets (DKK 1403-1411): for a creature under effect 91 the yeller swaps places with the first target.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AYellPutsTheYellerFirst(bool yelledAt)
    {
        var seeker = At(0, 10);
        if (yelledAt)
        {
            seeker.Character = seeker.Character.With(_w => { _w.Effects = [new ModernGoldBox.Core.Characters.Effect(91, 0, 255, 0)]; });
        }
        var near = At(1, 12);
        var middle = At(1, 14);
        var yeller = At(1, 16);
        var finder = Finder(Arena(), [seeker, near, middle, yeller]);
        finder.YellTarget = () => yeller;

        finder.CountTargets(seeker, 255, sameSide: false);

        Assert.Equal(yelledAt ? [yeller, middle, near] : [near, middle, yeller], finder.TargetIndices);
    }

    [Fact]
    public void TheDistanceIsInSquaresAndIgnoresTheWalls()
    {
        var seeker = At(0, 10);
        var other = At(1, 14);

        Assert.Equal(4, Finder(Arena((12, 5)), [seeker, other]).Distance(seeker, other));
    }

    [Fact]
    public void ACreatureCanAlwaysTargetItselfButNotNothing()
    {
        var self = At(0, 10);
        var finder = Finder(Arena(), [self]);

        Assert.True(finder.CanTarget(self, self, false));
        Assert.False(finder.CanTarget(self, null, false));
    }

    [Fact]
    public void AnAllyNeedsPermission()
    {
        var attacker = At(0, 10);
        var friend = At(0, 11);
        var finder = Finder(Arena(), [attacker, friend]);

        Assert.False(finder.CanTarget(attacker, friend, false));
        Assert.True(finder.CanTarget(attacker, friend, true));
    }

    [Fact]
    public void TheVetoesCanRefuseAndTheAttackersTargetIsPutBack()
    {
        var attacker = At(0, 10);
        var enemy = At(1, 11);
        var other = At(1, 12);
        attacker.Target = other;
        var veto = new Veto(refuseAttacker: true);

        Assert.False(Finder(Arena(), [attacker, enemy, other], veto: veto).CanTarget(attacker, enemy, false));
        Assert.Same(enemy, veto.SeenTarget);
        Assert.Same(other, attacker.Target);
        Assert.False(Finder(Arena(), [attacker, enemy], veto: new Veto(refuseTarget: true)).CanTarget(attacker, enemy, false));
    }

    [Fact]
    public void AValidTargetIsKept()
    {
        var attacker = At(0, 10);
        var kept = At(1, 12);
        var better = At(1, 11);
        attacker.Target = kept;

        Assert.True(Finder(Arena(), [attacker, kept, better]).AcquireTarget(attacker, 255, true, false, false));
        Assert.Same(kept, attacker.Target);
    }

    [Fact]
    public void ADeadSameSideOrDroppedTargetIsReplaced()
    {
        var attacker = At(0, 10);
        var dead = At(1, 12, enabled: false);
        dead.IconSize = 0;
        var live = At(1, 13);
        attacker.Target = dead;
        Assert.True(Finder(Arena(), [attacker, dead, live]).AcquireTarget(attacker, 255, true, false, false));
        Assert.Same(live, attacker.Target);

        var dropping = At(0, 10);
        var first = At(1, 12);
        var second = At(1, 14);
        dropping.Target = second;
        // The nearest is listed first and a roll of 1 picks it.
        Assert.True(Finder(Arena(), [dropping, first, second]).AcquireTarget(dropping, 255, true, true, false));
        Assert.Same(first, dropping.Target);
    }

    [Fact]
    public void TheRollPicksFromTheList()
    {
        var attacker = At(0, 10);
        var first = At(1, 12);
        var second = At(1, 14);

        Assert.True(Finder(Arena(), [attacker, first, second], rolls: [2]).AcquireTarget(attacker, 255, true, false, false));
        Assert.Same(second, attacker.Target);
    }

    // Lines 1860-1871: the retry ignores the terrain, and anyReachable then skips CanTarget, so a vetoed creature behind
    // a wall is taken only with it.
    [Fact]
    public void AnyReachableTakesATargetBehindAWallWithoutAskingTheVeto()
    {
        var walls = Arena((12, 5), (12, 4), (12, 6), (12, 3), (12, 7), (12, 2), (12, 8), (12, 1), (12, 9));
        var hidden = At(1, 14);
        var veto = new SelectiveVeto(hidden);

        var refusing = At(0, 10);
        Assert.False(Finder(walls, [refusing, hidden], veto: veto).AcquireTarget(refusing, 255, false, false, false));
        Assert.Null(refusing.Target);

        var seeker = At(0, 10);
        Assert.True(Finder(walls, [seeker, hidden], veto: veto).AcquireTarget(seeker, 255, true, false, false));
        Assert.Same(hidden, seeker.Target);
    }

    [Fact]
    public void ATargetBehindAWallIsFoundOnTheRetry()
    {
        var walls = Arena((12, 5), (12, 4), (12, 6), (12, 3), (12, 7), (12, 2), (12, 8), (12, 1), (12, 9));
        var hidden = At(1, 14);
        var attacker = At(0, 10);

        Assert.True(Finder(walls, [attacker, hidden]).AcquireTarget(attacker, 255, false, false, false));
        Assert.Same(hidden, attacker.Target);
    }

    [Fact]
    public void NothingInRangeFindsNoTarget()
    {
        var attacker = At(0, 10);

        Assert.False(Finder(Arena(), [attacker]).AcquireTarget(attacker, 255, true, false, false));
    }

    [Fact]
    public void AVetoedCreatureIsStruckOutAndTheNextIsTried()
    {
        var attacker = At(0, 10);
        var vetoed = At(1, 12);
        var open = At(1, 14);
        var veto = new SelectiveVeto(vetoed);

        // The first roll picks the vetoed creature, which is struck out; the second picks the other (a roll of 1 again would hit the empty slot).
        Assert.True(Finder(Arena(), [attacker, vetoed, open], rolls: [1, 2], veto: veto).AcquireTarget(attacker, 255, false, false, false));
        Assert.Same(open, attacker.Target);
    }

    private sealed class SelectiveVeto(RoundCreature refused) : ITargetVeto
    {
        public bool TargetRefuses(RoundCreature attacker, RoundCreature target) => ReferenceEquals(target, refused);

        public bool AttackerRefuses(RoundCreature attacker) => false;
    }
}
