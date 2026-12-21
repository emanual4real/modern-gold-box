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

    /// <summary>
    /// The arena icon's shape: 1 is one cell, which every new character has
    /// (chargen.pas:305). Terrain effects cover no cell for 0.
    /// </summary>
    public byte IconDimensions { get; init; } = 1;
    public byte IconHead { get; set; }
    public byte IconBody { get; set; }
    public byte IconSize { get; set; }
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
