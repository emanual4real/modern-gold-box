using Krynn.Core;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core;

/// <summary>Death Knights of Krynn: the Krynn layer plus DKK's own services and overrides.</summary>
public sealed class DeathKnightsGameModule : IGameModule
{
    public const string LayerId = "dkk";

    public string Id => LayerId;

    public string DisplayName => "Death Knights of Krynn";

    public IGameModule? Base { get; } = new KrynnModule();

    public void Register(GameServices services)
    {
        services.Register<ModernGoldBox.Core.Combat.ICombatPolicy>(new DeathKnightsOfKrynn.Core.Combat.DeathKnightsCombatPolicy());
    }
}
