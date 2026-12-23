namespace ModernGoldBox.Core;

/// <summary>
/// One layer of a game: Core's defaults, a family such as Krynn, or a single
/// game. A module names the module it builds on and registers the services it
/// adds or overrides.
/// </summary>
public interface IGameModule
{
    /// <summary>Stable layer name, such as "krynn" or "cok".</summary>
    string Id { get; }

    string DisplayName { get; }

    /// <summary>The module below this one, or null when it builds on Core only.</summary>
    IGameModule? Base { get; }

    /// <summary>Adds or replaces services; called once, after every base module.</summary>
    void Register(GameServices services);
}
