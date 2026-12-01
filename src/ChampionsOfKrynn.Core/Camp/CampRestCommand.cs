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

        return new(minutes, rest.Rest(minutes));
    }
}
