namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterAppearance
{
    private readonly byte[] iconColors =
    [
        0,
        0,
        0,
        0,
        0,
        0,
    ];

    public byte IconDimensions { get; init; }
    public byte IconHead { get; set; }
    public byte IconBody { get; set; }
    public byte IconSize { get; init; }
    public byte PartyOrder { get; init; }
    public IReadOnlyList<byte> IconColors => iconColors;

    public void SetIconColor(int index, byte value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= iconColors.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        iconColors[index] = value;
    }
}
