using ModernGoldBox.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Combat;

public static class CombatPartySpriteAppearanceResolver
{
    private static readonly byte[] DefaultColors = DefaultIconColors.Create();

    public static IReadOnlyList<byte> ResolveColors(
        IReadOnlyList<byte> sourceColors)
    {
        ArgumentNullException.ThrowIfNull(sourceColors);
        if (sourceColors.Count < DefaultColors.Length)
        {
            throw new ArgumentException(
                "Party sprite appearance requires six icon colors.",
                nameof(sourceColors));
        }

        for (var index = 0;
             index < DefaultColors.Length;
             index++)
        {
            if (sourceColors[index] != 0)
            {
                return sourceColors;
            }
        }

        // Older native saves can contain an uninitialized all-zero
        // palette. Recover the source chargen defaults only for display.
        return DefaultColors;
    }
}
