namespace ModernGoldBox.Core.Characters;

/// <summary>One creature's effect list, as <see cref="EffectAging"/> walks it.</summary>
public interface IAgingEffects<TNode>
    where TNode : class
{
    /// <summary>The list as it stands; removal handlers change it during a walk.</summary>
    IReadOnlyList<TNode> Nodes { get; }

    /// <summary>Minutes left; 0 for no end.</summary>
    int Duration(TNode node);

    /// <summary>Takes <paramref name="step"/> off a node and returns the node that now stands in its place.</summary>
    TNode Shorten(TNode node, byte step);

    /// <summary>FxEngine.RemoveEffect: runs the node's handler and takes it off the list.</summary>
    void Expire(TNode node);
}

/// <summary>gametime.pas:TimeOutEffects (CoK 85-159, DKK 64-139): the clock's span comes off every running effect.</summary>
public static class EffectAging
{
    private static readonly ushort[] UnitScale = [10, 10, 6, 24, 30, 12, 256];

    /// <summary>
    /// Ages the party's effects in steps of at most ten minutes. Outside camp every member is aged; in camp only those that
    /// still have a timed effect, and nothing happens when none has.
    /// </summary>
    /// <param name="camping">The party is in the camp (interfaceState = CAMPING).</param>
    /// <param name="running">effFlags (DKK effectsRunning), one for each member in party order.</param>
    /// <param name="count">The span, in <paramref name="unit"/>s.</param>
    /// <param name="unit">The clock unit; 1 is minutes.</param>
    /// <param name="ageMember">Ages one member by a step and says whether a timed effect remains.</param>
    // SOURCE DEFECT: (CoK gametime.pas:110-115, DKK 89-94) only units above minutes are converted, so a span of ticks (unit
    // 0) ages effects as that many minutes, not tenths of a minute. The total is a Word and wraps.
    public static void TimeOut(bool camping, Span<bool> running, byte count, int unit, Func<int, byte, bool> ageMember)
    {
        ArgumentNullException.ThrowIfNull(ageMember);
        if (!camping)
        {
            running.Fill(true);
        }
        else if (!running.Contains(true))
        {
            return;
        }

        var total = (ushort)count;
        for (var u = unit; u > 1; u--)
        {
            total = unchecked((ushort)(UnitScale[u - 1] * total));
        }

        while (total > 0)
        {
            var step = (byte)Math.Min((int)total, 10);
            for (var member = 0; member < running.Length; member++)
            {
                if (running[member])
                {
                    running[member] = ageMember(member, step);
                }
            }

            total -= step;
        }
    }

    /// <summary>
    /// One step for one creature: from the head to the tail found at the start, a permanent effect is skipped, a longer one
    /// loses the step, and one that runs out is removed.
    /// </summary>
    /// <returns>Whether a timed effect remains.</returns>
    // SOURCE DEFECT: (CoK gametime.pas:140-141, DKK 121-122) when the second effect runs out the walk resumes at the first,
    // which loses the step again, as do the ones after it.
    // SOURCE DEFECT (C# requirement): (DKK gametime.pas:93-95) the next of the first effect of a creature with none is read
    // from nil; nothing is read. A removal handler that also takes away the following node leaves the source reading freed
    // memory; the walk goes on from the next node that was on the list at the start and still is. When the handler takes away
    // the tail, the source compares against a freed pointer; effects the handler added are not aged.
    public static bool Age<TNode>(IAgingEffects<TNode> effects, byte step)
        where TNode : class
    {
        ArgumentNullException.ThrowIfNull(effects);
        if (effects.Nodes.Count == 0)
        {
            return false;
        }

        var original = effects.Nodes.ToList();
        var tail = original[^1];
        var node = original[0];
        var previous = node;
        var running = false;
        var done = false;
        while (node is not null && !done && !PastTail(effects.Nodes, original, node))
        {
            done = ReferenceEquals(node, tail);
            var duration = effects.Duration(node);
            if (duration == 0)
            {
                node = Next(effects.Nodes, node);
            }
            else if (step < duration)
            {
                var index = IndexOf(original, node);
                var shortened = effects.Shorten(node, step);
                if (index >= 0)
                {
                    original[index] = shortened;
                }

                running = true;
                node = Next(effects.Nodes, shortened);
            }
            else
            {
                var next = Next(effects.Nodes, node);
                effects.Expire(node);
                var head = effects.Nodes.Count > 0 ? effects.Nodes[0] : null;
                node = ReferenceEquals(previous, head) ? head : Standing(effects.Nodes, original, next);
            }

            previous = Before(effects.Nodes, node);
        }

        for (; node is not null; node = Next(effects.Nodes, node))
        {
            running |= effects.Duration(node) > 0;
        }

        return running;
    }

    // Nodes a handler added are appended to the list. They are past the tail even when a handler has taken the tail away.
    private static bool PastTail<TNode>(IReadOnlyList<TNode> nodes, List<TNode> original, TNode node)
        where TNode : class
    {
        var start = IndexOf(nodes, node);
        return start >= 0 && !nodes.Skip(start).Any(later => IndexOf(original, later) >= 0);
    }

    private static int IndexOf<TNode>(IReadOnlyList<TNode> nodes, TNode node)
        where TNode : class
    {
        for (var index = 0; index < nodes.Count; index++)
        {
            if (ReferenceEquals(nodes[index], node))
            {
                return index;
            }
        }

        return -1;
    }

    private static TNode? Next<TNode>(IReadOnlyList<TNode> nodes, TNode node)
        where TNode : class
    {
        var index = IndexOf(nodes, node);
        return index >= 0 && index + 1 < nodes.Count ? nodes[index + 1] : null;
    }

    private static TNode? Standing<TNode>(IReadOnlyList<TNode> nodes, List<TNode> original, TNode? node)
        where TNode : class
    {
        if (node is null || IndexOf(nodes, node) >= 0)
        {
            return node;
        }

        var start = IndexOf(original, node);
        return start < 0 ? null : original.Skip(start + 1).FirstOrDefault(later => IndexOf(nodes, later) >= 0);
    }

    // The source's prev: the node before this one, the head for the head, the last when the walk has run off the end.
    private static TNode? Before<TNode>(IReadOnlyList<TNode> nodes, TNode? node)
        where TNode : class
    {
        if (nodes.Count == 0)
        {
            return null;
        }

        if (node is null)
        {
            return nodes[^1];
        }

        var index = IndexOf(nodes, node);
        return index < 0 ? null : nodes[Math.Max(index - 1, 0)];
    }
}
