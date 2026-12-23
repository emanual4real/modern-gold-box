using ModernGoldBox.Core;

namespace Krynn.Core;

/// <summary>
/// The Krynn layer shared by Champions, Death Knights and Dark Queen of
/// Krynn. It sits on ModernGoldBox.Core; each game module builds on it and
/// overrides what differs. It registers nothing yet; shared rules move here
/// slice by slice after both Pascal sources are compared.
/// </summary>
public sealed class KrynnModule : IGameModule
{
    public const string LayerId = "krynn";

    public string Id => LayerId;

    public string DisplayName => "Krynn";

    public IGameModule? Base => null;

    public void Register(GameServices services)
    {
    }
}
