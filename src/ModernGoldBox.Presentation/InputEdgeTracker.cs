namespace ModernGoldBox.Presentation;

public sealed class InputEdgeTracker<T>
    where T : notnull
{
    private HashSet<T> previous = [];
    private HashSet<T> pressed = [];
    private HashSet<T> released = [];

    public void Update(IEnumerable<T> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        var current = held.ToHashSet();
        pressed = current
            .Except(previous)
            .ToHashSet();
        released = previous
            .Except(current)
            .ToHashSet();
        previous = current;
    }

    public void Reset(IEnumerable<T> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        previous = held.ToHashSet();
        pressed = [];
        released = [];
    }

    /// <summary>
    /// Reports <paramref name="input"/> as pressed until the next update,
    /// as if it had just gone down: for a key typed earlier that waited in
    /// a buffer. Held state is unchanged.
    /// </summary>
    public void Inject(T input)
    {
        ArgumentNullException.ThrowIfNull(input);
        pressed.Add(input);
    }

    public bool AnyPressed => pressed.Count > 0;

    /// <summary>The inputs that went down on the last update.</summary>
    public IReadOnlyCollection<T> Pressed => pressed;

    public bool IsPressed(T input) =>
        pressed.Contains(input);

    public bool IsReleased(T input) =>
        released.Contains(input);
}
