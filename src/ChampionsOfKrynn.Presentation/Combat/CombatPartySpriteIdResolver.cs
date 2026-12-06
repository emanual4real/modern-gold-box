namespace ChampionsOfKrynn.Presentation.Combat;

public static class CombatPartySpriteIdResolver
{
    public static byte Resolve(
        byte baseId,
        byte iconSize,
        byte frameOffset)
    {
        if (iconSize is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(
                nameof(iconSize),
                iconSize,
                "Party icon size must be 1 or 2.");
        }
        if (frameOffset is not (0 or 128))
        {
            throw new ArgumentOutOfRangeException(
                nameof(frameOffset),
                frameOffset,
                "Party sprite frame offset must be 0 or 128.");
        }

        return checked((byte)(
            baseId +
            (iconSize == 2 ? 64 : 0) +
            frameOffset));
    }
}
