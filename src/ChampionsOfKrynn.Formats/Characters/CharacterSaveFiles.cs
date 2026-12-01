namespace ChampionsOfKrynn.Formats.Characters;

public sealed record CharacterSaveFiles(string Character, string Items, string Effects)
{
    public IReadOnlyList<string> All => [Character, Items, Effects];
}
