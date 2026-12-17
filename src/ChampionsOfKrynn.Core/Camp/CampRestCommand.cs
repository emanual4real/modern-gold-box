using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

// NOOP: no shell uses this batch rest stand-in since ChampionsOfKrynn.Console
// was removed; only tests exercise it. MonoGame camp rests through the stepped
// CampRestProcess. Kept for now; delete or reconnect later.
public sealed class CampRestCommand
{
    private readonly CampSpellPreparation preparation;
    private readonly ICampRestService rest;

    public CampRestCommand(CampSpellPreparation preparation, ICampRestService rest)
    {
        this.preparation = preparation ?? throw new ArgumentNullException(nameof(preparation));
        this.rest = rest ?? throw new ArgumentNullException(nameof(rest));
    }

    public CampRestResult Execute(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var minutes = CalculateMinutes(party);
        var outcome = rest.Rest(minutes);
        return Execute(party, outcome);
    }

    public int CalculateMinutes(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var minutes = 0;
        foreach (var member in party.Members)
        {
            minutes = Math.Max(
                minutes,
                preparation.CalculateMinutes(member));
        }

        return minutes;
    }

    public CampRestResult Execute(
        Party party,
        CampRestOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(outcome);
        var minutes = CalculateMinutes(party);
        ArgumentOutOfRangeException.ThrowIfNegative(
            outcome.ElapsedMinutes);
        if (outcome.ElapsedMinutes > minutes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(outcome),
                $"Elapsed rest time cannot exceed {minutes} minutes.");
        }
        if (!outcome.Interrupted &&
            outcome.ElapsedMinutes != minutes)
        {
            throw new ArgumentException(
                "An uninterrupted rest must complete the planned time.",
                nameof(outcome));
        }

        var completions = new List<CampSpellCompletion>();
        foreach (var member in party.Members)
        {
            completions.AddRange(preparation.Advance(member, outcome.ElapsedMinutes));
        }

        return new(minutes, outcome.Interrupted, outcome.ElapsedMinutes, completions);
    }
}
