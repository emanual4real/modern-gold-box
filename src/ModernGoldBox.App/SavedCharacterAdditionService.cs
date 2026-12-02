using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Characters;

namespace ModernGoldBox.App;

public sealed class SavedCharacterAdditionService
{
    private readonly CharacterSaveReader saveReader;
    private readonly CharacterDerivedStatCalculator derivedStats;

    public SavedCharacterAdditionService(
        CharacterSaveReader saveReader,
        CharacterDerivedStatCalculator derivedStats)
    {
        this.saveReader = saveReader ??
            throw new ArgumentNullException(nameof(saveReader));
        this.derivedStats = derivedStats ??
            throw new ArgumentNullException(nameof(derivedStats));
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

        if (character.Identity.Npc > 0x7F)
        {
            derivedStats.Recalculate(character);
        }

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
