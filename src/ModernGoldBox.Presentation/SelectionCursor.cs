namespace ModernGoldBox.Presentation;

public static class SelectionCursor
{
    public static int Move(
        int current,
        int amount,
        int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            count,
            0);
        return (current + amount % count + count) % count;
    }
}
