namespace ChampionsOfKrynn.Formats.Characters;

internal static class CharacterStandaloneFileCleanup
{
    public static void Delete(
        Core.Characters.Party party,
        string directory)
    {
        ArgumentNullException.ThrowIfNull(party);
        var saves = new CreatedCharacterSaveService(
            directory);
        foreach (var member in party.Members)
        {
            var stem =
                CharacterSaveFileName.CreateStem(
                    member.Identity.Name);
            if (stem.Length == 0)
            {
                throw new IOException(
                    $"Character {member.Identity.Name} has no valid standalone save name.");
            }
            saves.Delete(member, stem);
        }
    }
}
