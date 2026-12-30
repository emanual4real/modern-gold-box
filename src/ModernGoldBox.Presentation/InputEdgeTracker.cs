namespace ModernGoldBox.Presentation;

/// <summary>Which inputs went down or up between two updates.</summary>
/// <param name="repeats">
/// The inputs that are pressed again while held, as a DOS keyboard repeats its last key; null for none. After
/// <see cref="RepeatDelay"/> updates the held input is pressed every <see cref="RepeatInterval"/> updates.
/// </param>
public sealed class InputEdgeTracker<T>(Func<T, bool>? repeats = null)
    where T : notnull
{
    /// <summary>Half a second at 60 updates a second.</summary>
    public const int RepeatDelay = 30;

    public const int RepeatInterval = 4;

    private HashSet<T> previous = [];
    private HashSet<T> pressed = [];
    private HashSet<T> released = [];

    // The last repeating input to go down, while it is held, and the updates since.
    private T? repeating;
    private bool isRepeating;
    private int heldUpdates;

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
        Repeat(current);
    }

    private void Repeat(HashSet<T> current)
    {
        if (repeats is null)
        {
            return;
        }

        var fresh = pressed.Where(repeats).ToList();
        if (fresh.Count > 0)
        {
            (repeating, isRepeating, heldUpdates) = (fresh[^1], true, 0);
        }
        else if (isRepeating && current.Contains(repeating!))
        {
            heldUpdates++;
            if (heldUpdates >= RepeatDelay && (heldUpdates - RepeatDelay) % RepeatInterval == 0)
            {
                pressed.Add(repeating!);
            }
        }
        else
        {
            isRepeating = false;
        }
    }

    /// <summary>A key already held here does not repeat until it is pressed again.</summary>
    public void Reset(IEnumerable<T> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        previous = held.ToHashSet();
        pressed = [];
        released = [];
        isRepeating = false;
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
