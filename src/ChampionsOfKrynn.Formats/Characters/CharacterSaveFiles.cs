namespace ChampionsOfKrynn.Formats.Characters;

public sealed record CharacterSaveFiles(
    string Character,
    string Items,
    string Effects,
    string Modern = "")
{
    public IReadOnlyList<string> All =>
        string.IsNullOrEmpty(Modern) ? [Character, Items, Effects] : [Character, Items, Effects, Modern];
}
