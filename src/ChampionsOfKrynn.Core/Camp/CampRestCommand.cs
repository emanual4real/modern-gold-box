using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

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
        var minutes = 0;
        foreach (var member in party.Members)
        {
            minutes = Math.Max(minutes, preparation.CalculateMinutes(member));
        }

        var outcome = rest.Rest(minutes);
        var completions = new List<CampSpellCompletion>();
        foreach (var member in party.Members)
        {
            completions.AddRange(preparation.Advance(member, outcome.ElapsedMinutes));
        }

        return new(minutes, outcome.Interrupted, outcome.ElapsedMinutes, completions);
    }
}
