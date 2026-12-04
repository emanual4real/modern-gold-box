using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Core.Tests;

internal sealed class AlwaysCopyProtectionChallenge(bool result = true)
    : ICampCopyProtectionChallenge
{
    public bool Verify() => result;
}
