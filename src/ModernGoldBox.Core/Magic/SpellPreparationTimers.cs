namespace ModernGoldBox.Core.Magic;

/// <summary>What the rest timers ask of the resting party. Members are numbered from 0 in party order.</summary>
public interface ISpellPreparationParty
{
    int MemberCount { get; }

    /// <summary>The member's preparation wait before any spell is finished (<c>spellPrep</c>).</summary>
    int PreparationWait(int member);

    void SetPreparationWait(int member, int wait);

    /// <summary>
    /// gametime.pas:CheckScribeDone: with <paramref name="done"/> false, finishes the next spell being scribed and sets it; with
    /// <paramref name="done"/> true, returns the next one's level. 0 when there is none.
    /// </summary>
    byte CheckScribeDone(int member, ref bool done);

    /// <summary>gametime.pas:CheckMemorizeDone: the same for a spell being memorized.</summary>
    byte CheckMemorizeDone(int member, ref bool done);
}

/// <summary>gametime.pas:AdvanceSpellPrep and AdvanceSpellPrepBase (CoK 431-482, DKK 407-458), one call of each per rest step.</summary>
public static class SpellPreparationTimers
{
    /// <summary>
    /// Counts each member's timer down. A member whose timer is out and whose wait is over has the next spell finished, and the
    /// timer restarts at three times the following spell's level.
    /// </summary>
    public static void Advance(ISpellPreparationParty party, Span<byte> timers)
    {
        ArgumentNullException.ThrowIfNull(party);
        for (var member = 0; member < party.MemberCount; member++)
        {
            if (timers[member] > 0)
            {
                timers[member]--;
            }

            if (timers[member] == 0 && party.PreparationWait(member) == 0)
            {
                Next(party, timers, member, done: false);
            }
        }
    }

    /// <summary>
    /// Counts rest steps in <paramref name="tick"/>; every twelfth, each member's wait drops by one, and at zero the member's timer
    /// starts at three times the level of the first spell to prepare.
    /// </summary>
    public static void AdvanceWaits(ISpellPreparationParty party, Span<byte> timers, ref byte tick)
    {
        ArgumentNullException.ThrowIfNull(party);
        tick = unchecked((byte)(tick + 1));
        if (tick < 12)
        {
            return;
        }

        tick = 0;
        for (var member = 0; member < party.MemberCount; member++)
        {
            var wait = party.PreparationWait(member);
            if (wait <= 0)
            {
                continue;
            }

            party.SetPreparationWait(member, wait - 1);
            if (wait == 1)
            {
                Next(party, timers, member, done: true);
            }
        }
    }

    private static void Next(ISpellPreparationParty party, Span<byte> timers, int member, bool done)
    {
        var level = party.CheckScribeDone(member, ref done);
        if (level == 0)
        {
            level = party.CheckMemorizeDone(member, ref done);
        }

        timers[member] = unchecked((byte)(level * 3));
    }
}
