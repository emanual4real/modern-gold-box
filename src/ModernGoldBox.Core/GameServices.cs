namespace ModernGoldBox.Core;

/// <summary>
/// The service registry a game is built from. Layers register services in
/// order (Core, then a family such as Krynn, then the game); a later layer
/// replaces an earlier registration of the same service type, so each layer
/// can override the ones below it.
/// </summary>
public sealed class GameServices
{
    private readonly Dictionary<Type, Registration> registrations = [];
    private readonly List<string> layers = [];

    /// <summary>Names of the layers begun so far, lowest first.</summary>
    public IReadOnlyList<string> Layers => layers;

    /// <summary>The layer currently registering, or null before the first.</summary>
    public string? CurrentLayer => layers.Count == 0 ? null : layers[^1];

    /// <summary>Starts a layer; later registrations belong to and override earlier ones.</summary>
    public void BeginLayer(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (layers.Contains(name))
        {
            throw new InvalidOperationException($"Layer '{name}' was already begun.");
        }

        layers.Add(name);
    }

    /// <summary>Registers a ready instance, replacing any earlier registration.</summary>
    public void Register<T>(T instance) where T : class
    {
        ArgumentNullException.ThrowIfNull(instance);
        Add<T>(_ => instance);
    }

    /// <summary>
    /// Registers a factory, replacing any earlier registration. The factory runs
    /// once, on first use, and may ask for other services; this lets an override
    /// wrap the service it replaced (see <see cref="GetFromLayer{T}"/>).
    /// </summary>
    public void Register<T>(Func<GameServices, T> factory) where T : class
    {
        ArgumentNullException.ThrowIfNull(factory);
        Add<T>(factory);
    }

    /// <summary>Returns the winning registration of <typeparamref name="T"/>.</summary>
    public T Get<T>() where T : class
        => TryGet<T>() ?? throw new InvalidOperationException(
            $"No service registered for {typeof(T).FullName}.");

    public T? TryGet<T>() where T : class
        => registrations.TryGetValue(typeof(T), out var entry)
            ? (T)entry.Resolve(this)
            : null;

    /// <summary>The layer whose registration of <typeparamref name="T"/> wins, or null.</summary>
    public string? OwnerLayer<T>() where T : class
        => registrations.TryGetValue(typeof(T), out var entry) ? entry.Layer : null;

    /// <summary>
    /// The registration of <typeparamref name="T"/> made by the given layer or,
    /// failing that, the nearest layer below it. Lets an override delegate to
    /// the behavior it replaced.
    /// </summary>
    public T? GetFromLayer<T>(string layer) where T : class
    {
        var index = layers.IndexOf(layer);
        if (index < 0 || !registrations.TryGetValue(typeof(T), out var entry))
        {
            return null;
        }

        for (var current = entry; current is not null; current = current.Replaced)
        {
            if (layers.IndexOf(current.Layer) <= index)
            {
                return (T)current.Resolve(this);
            }
        }

        return null;
    }

    private void Add<T>(Func<GameServices, T> factory) where T : class
    {
        var layer = CurrentLayer
            ?? throw new InvalidOperationException("Begin a layer before registering services.");
        registrations.TryGetValue(typeof(T), out var replaced);
        // A layer registering the same service twice replaces its own entry.
        if (replaced is not null && replaced.Layer == layer)
        {
            replaced = replaced.Replaced;
        }

        registrations[typeof(T)] = new Registration(layer, s => factory(s), replaced);
    }

    private sealed class Registration(
        string layer, Func<GameServices, object> factory, Registration? replaced)
    {
        private object? value;
        private bool resolving;

        public string Layer { get; } = layer;

        public Registration? Replaced { get; } = replaced;

        public object Resolve(GameServices services)
        {
            if (value is not null)
            {
                return value;
            }

            if (resolving)
            {
                throw new InvalidOperationException("Circular service dependency.");
            }

            resolving = true;
            try
            {
                return value = factory(services);
            }
            finally
            {
                resolving = false;
            }
        }
    }
}
