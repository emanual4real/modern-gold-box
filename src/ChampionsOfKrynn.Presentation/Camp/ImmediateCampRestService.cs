using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed class ImmediateCampRestService : ICampRestService
{
    public CampRestOutcome Rest(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        return new(minutes, false);
    }
}
