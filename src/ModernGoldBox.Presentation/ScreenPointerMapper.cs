namespace ModernGoldBox.Presentation;

public sealed class ScreenPointerMapper
{
    public bool TryMap(
        int pointerX,
        int pointerY,
        int displayWidth,
        int displayHeight,
        out int column,
        out int row)
    {
        column = 0;
        row = 0;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            displayWidth,
            0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            displayHeight,
            0);
        if (pointerX < 0 ||
            pointerY < 0 ||
            pointerX >= displayWidth ||
            pointerY >= displayHeight)
        {
            return false;
        }

        column = pointerX * 40 / displayWidth;
        row = pointerY * 25 / displayHeight;
        return true;
    }

    public bool TryMap(
        int pointerX,
        int pointerY,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight,
        out int column,
        out int row) =>
        TryMap(
            pointerX - viewportX,
            pointerY - viewportY,
            viewportWidth,
            viewportHeight,
            out column,
            out row);
}
