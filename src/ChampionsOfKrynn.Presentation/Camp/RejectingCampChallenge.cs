using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed class RejectingCampChallenge
    : ICampCopyProtectionChallenge
{
    public bool Verify() => false;
}
