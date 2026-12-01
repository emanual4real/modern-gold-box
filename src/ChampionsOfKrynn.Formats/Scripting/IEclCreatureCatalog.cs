using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Formats.Scripting;

public interface IEclCreatureCatalog
{
    Character Create(
        byte creatureId,
        int encounterIndex);
}
