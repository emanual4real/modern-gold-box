namespace ChampionsOfKrynn.Formats.Characters;

public sealed record PartySaveFiles(
    string Manifest,
    IReadOnlyList<CharacterSaveFiles> Characters)
{
    public IReadOnlyList<string> All =>
        [Manifest, .. Characters.SelectMany(files => files.All)];
}
