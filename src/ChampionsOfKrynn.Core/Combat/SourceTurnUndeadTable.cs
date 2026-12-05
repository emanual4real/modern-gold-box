namespace ChampionsOfKrynn.Core.Combat;

public sealed class SourceTurnUndeadTable : ITurnUndeadTable
{
    private static readonly sbyte[,] Requirements =
    {
        { 10, 7, 4, 1, 1, 0, 0, -1, -1, -1, -1, -1, -1 },
        { 13, 10, 7, 1, 1, 0, 0, 0, -1, -1, -1, -1, -1 },
        { 16, 13, 10, 4, 1, 1, 0, 0, 0, 0, 0, 0, 0 },
        { 19, 16, 13, 7, 4, 1, 1, 0, 0, 0, 0, 0, 0 },
        { 20, 19, 16, 10, 7, 4, 1, 1, 0, 0, 0, 0, 0 },
        { 99, 20, 19, 13, 10, 7, 4, 1, 1, 1, 1, 1, 1 },
        { 99, 99, 20, 16, 13, 10, 7, 4, 1, 1, 1, 1, 1 },
        { 99, 99, 99, 20, 16, 13, 10, 7, 4, 4, 4, 4, 4 },
        { 99, 99, 99, 99, 20, 16, 13, 10, 7, 7, 7, 7, 7 },
        { 99, 99, 99, 99, 99, 20, 16, 13, 10, 10, 10, 10, 10 },
        { 99, 99, 99, 99, 99, 99, 20, 16, 13, 10, 10, 10, 10 },
        { 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99 },
    };

    public sbyte GetRequirement(
        int undeadLevel,
        int turningLevel)
    {
        if (undeadLevel is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(
                nameof(undeadLevel));
        }
        if (turningLevel is < 1 or > 13)
        {
            throw new ArgumentOutOfRangeException(
                nameof(turningLevel));
        }

        return Requirements[
            undeadLevel - 1,
            turningLevel - 1];
    }
}
