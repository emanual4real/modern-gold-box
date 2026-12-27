using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

/// <summary>gametime.pas:TimeOutEffects (CoK 85-159, DKK 64-139).</summary>
public sealed class EffectAgingTests
{
    private sealed class List_(params Effect[] effects) : IAgingEffects<Effect>
    {
        public List<Effect> Live { get; } = [.. effects];
        public List<byte> Expired { get; } = [];
        public Action<List<Effect>, Effect>? OnExpire { get; init; }

        public IReadOnlyList<Effect> Nodes => Live;

        public int Duration(Effect node) => node.Duration;

        public Effect Shorten(Effect node, byte step)
        {
            node.Duration -= step;
            return node;
        }

        public void Expire(Effect node)
        {
            Expired.Add(node.Id);
            OnExpire?.Invoke(Live, node);
            Live.Remove(node);
        }
    }

    private static Effect Timed(byte id, ushort minutes) => new(id, minutes, 0, 0);

    private static (byte, ushort)[] Left(List_ list) => [.. list.Live.Select(e => (e.Id, e.Duration))];

    [Fact]
    public void ShortensTimedEffectsAndSkipsPermanentOnes()
    {
        var list = new List_(Timed(1, 0), Timed(2, 30));

        Assert.True(EffectAging.Age(list, 10));
        Assert.Equal([(1, 0), (2, 20)], Left(list));
    }

    // gametime.pas: only the second effect's removal restarts the walk at the first.
    [Fact]
    public void RemovingTheSecondEffectAgesTheFirstAgain()
    {
        var list = new List_(Timed(1, 30), Timed(2, 5), Timed(3, 30));

        Assert.True(EffectAging.Age(list, 10));
        Assert.Equal([(1, 10), (3, 20)], Left(list));
    }

    [Fact]
    public void RemovingTheFirstEffectGoesOnToTheNext()
    {
        var list = new List_(Timed(1, 5), Timed(2, 30));

        Assert.True(EffectAging.Age(list, 10));
        Assert.Equal([(2, 20)], Left(list));
    }

    [Fact]
    public void AnEffectAddedByAHandlerIsNotAgedInTheSameStep()
    {
        var list = new List_(Timed(1, 30), Timed(2, 30), Timed(3, 5))
        {
            OnExpire = (live, _) => live.Add(Timed(4, 30)),
        };

        Assert.True(EffectAging.Age(list, 10));
        Assert.Equal([(1, 20), (2, 20), (4, 30)], Left(list));
    }

    // SOURCE DEFECT (C# requirement): a handler that takes the tail away and adds another effect.
    [Fact]
    public void AnAddedEffectIsNotAgedWhenTheTailWasTakenAway()
    {
        // The second effect's removal restarts the walk, which reaches the added effect after aging the first again.
        var tail = Timed(3, 30);
        var list = new List_(Timed(1, 30), Timed(2, 5), tail)
        {
            OnExpire = (live, _) =>
            {
                live.Remove(tail);
                live.Add(Timed(4, 30));
            },
        };

        Assert.True(EffectAging.Age(list, 10));
        Assert.Equal([(1, 10), (4, 30)], Left(list));
    }

    // SOURCE DEFECT (C# requirement): a handler that also takes the following node away.
    [Fact]
    public void GoesOnPastANodeAHandlerTookAway()
    {
        var doomed = Timed(2, 30);
        var list = new List_(Timed(1, 5), doomed, Timed(3, 30))
        {
            OnExpire = (live, _) => live.Remove(doomed),
        };

        Assert.True(EffectAging.Age(list, 10));
        Assert.Equal([(3, 20)], Left(list));
    }

    [Fact]
    public void SaysWhenNothingTimedIsLeft()
    {
        Assert.False(EffectAging.Age(new List_(Timed(1, 0), Timed(2, 5)), 10));
        Assert.False(EffectAging.Age(new List_(), 10));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public void CampAgesOnlyMembersStillRunningInStepsOfTen(bool camping, int firstAged)
    {
        var running = new[] { false, true, false };
        var steps = new List<(int Member, byte Step)>();

        EffectAging.TimeOut(camping, running, 25, 1, (member, step) =>
        {
            steps.Add((member, step));
            return true;
        });

        Assert.Equal(firstAged * 3, steps.Count);
        Assert.Equal([10, 10, 5], steps.Where(s => s.Member == 1).Select(s => (int)s.Step));
    }

    // Lines 110-115: units above minutes are multiplied out; a member with nothing left is skipped from the next step.
    [Fact]
    public void ConvertsHoursAndDropsAMemberWithNothingLeft()
    {
        var running = new[] { true };
        var steps = 0;

        EffectAging.TimeOut(false, running, 1, 3, (_, _) => ++steps < 2);

        Assert.Equal(2, steps);
        Assert.False(running[0]);
    }
}
