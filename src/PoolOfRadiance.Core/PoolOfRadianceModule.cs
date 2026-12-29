using ModernGoldBox.Core;

namespace PoolOfRadiance.Core;

/// <summary>Pool of Radiance. It builds on Core only: it is a Forgotten Realms game, not a Krynn one.</summary>
public sealed class PoolOfRadianceModule : IGameModule
{
    public const string LayerId = "por";

    public const string GameId = "pool-of-radiance";

    public string Id => LayerId;

    public string DisplayName => "Pool of Radiance";

    public IGameModule? Base => null;

    public void Register(GameServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Register<ModernGoldBox.Core.Combat.ICombatPolicy>(new Combat.PoolCombatPolicy());
    }
}
