namespace ModernGoldBox.Core;

/// <summary>Builds a <see cref="GameServices"/> from a module and its bases.</summary>
public static class GameComposer
{
    /// <summary>Layer name of the services Core itself registers.</summary>
    public const string CoreLayer = "core";

    /// <summary>
    /// Registers Core's defaults, then each base module from the bottom up,
    /// then <paramref name="module"/>, so the top module's overrides win.
    /// </summary>
    public static GameServices Compose(IGameModule module, Action<GameServices>? coreDefaults = null)
    {
        ArgumentNullException.ThrowIfNull(module);
        var chain = new List<IGameModule>();
        for (var m = module; m is not null; m = m.Base)
        {
            if (chain.Contains(m))
            {
                throw new InvalidOperationException($"Module '{m.Id}' is its own base.");
            }

            chain.Add(m);
        }

        chain.Reverse();
        var services = new GameServices();
        services.BeginLayer(CoreLayer);
        coreDefaults?.Invoke(services);
        foreach (var m in chain)
        {
            services.BeginLayer(m.Id);
            m.Register(services);
        }

        return services;
    }
}
