using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>
/// The outcome of one character view input. Enter and a typed hotkey
/// return the same result, so a host handles both through one path.
/// </summary>
public readonly record struct CharacterViewResult(
    CharacterViewResultKind Kind,
    Item? Item = null)
{
    public static CharacterViewResult Continue { get; } =
        new(CharacterViewResultKind.Continue);

    public static CharacterViewResult Exit { get; } =
        new(CharacterViewResultKind.Exit);

    public static CharacterViewResult UseItem(Item item) =>
        new(
            CharacterViewResultKind.UseItem,
            item ?? throw new ArgumentNullException(nameof(item)));
}
