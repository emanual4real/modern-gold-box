using Krynn.Core;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core;

/// <summary>Champions of Krynn: the Krynn layer plus CoK's own services and overrides.</summary>
public sealed class ChampionsGameModule : IGameModule
{
    public const string LayerId = "cok";

    public string Id => LayerId;

    public string DisplayName => "Champions of Krynn";

    public IGameModule? Base { get; } = new KrynnModule();

    public void Register(GameServices services)
    {
        services.Register<ModernGoldBox.Core.Combat.ICombatPolicy>(new ChampionsOfKrynn.Core.Combat.ChampionsCombatPolicy());
    }
}
