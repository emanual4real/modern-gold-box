using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class SavedCharacterAdditionService
{
    private readonly CharacterSaveReader saveReader;
    private readonly CharacterDerivedStatCalculator derivedStats;
    private readonly Func<BaseItemCatalog>? loadBaseItems;

    public SavedCharacterAdditionService(
        CharacterSaveReader saveReader,
        CharacterDerivedStatCalculator derivedStats,
        Func<BaseItemCatalog>? loadBaseItems = null)
    {
        this.saveReader = saveReader ??
            throw new ArgumentNullException(nameof(saveReader));
        this.derivedStats = derivedStats ??
            throw new ArgumentNullException(nameof(derivedStats));
        this.loadBaseItems = loadBaseItems;
    }

    public IReadOnlyList<string> DiscoverSavedCharacters(string saveDirectory) =>
        saveReader.Discover(saveDirectory);

    public PartyAdditionFailure AddToParty(
        Party party,
        string saveDirectory,
        string fileStem)
    {
        ArgumentNullException.ThrowIfNull(party);
        var character = saveReader.Read(
            saveDirectory,
            fileStem,
            NextCharacterId(party),
            itemIndex => new(checked(itemIndex + 1)));

        var failure = PartyAdditionPolicy.Check(party, character);
        if (failure != PartyAdditionFailure.None)
        {
            return failure;
        }

        if (party.Members.Count >= Party.MaximumMembers)
        {
            return PartyAdditionFailure.PartyLimit;
        }

        // saveload.pas:LoadChar, lines 511-512: RecalcStats, then
        // RecalcClassStats.
        // PORT DEFECT (line 511): RecalcStats is skipped without an item
        // catalog.
        if (loadBaseItems is not null)
        {
            new EquipmentRecalculationService(
                loadBaseItems()).Recalculate(character);
        }
        derivedStats.Recalculate(character);

        party.Add(character);
        party.Select(character.Identity.Id);
        return PartyAdditionFailure.None;
    }

    private static CharacterId NextCharacterId(Party party)
    {
        var value = 1;
        while (party.Members.Any(
            member => member.Identity.Id.Value == value))
        {
            value = checked(value + 1);
        }

        return new(value);
    }
}
