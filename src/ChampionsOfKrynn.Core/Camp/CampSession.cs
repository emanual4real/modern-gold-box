using ChampionsOfKrynn.Core.Characters;

using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampSession
{
    public CampSession(Party party)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
    }

    public Party Party { get; }
    public CampOptions Options { get; } = new();
    public int SaveCountSinceChallenge { get; private set; }
    public bool IsActive { get; private set; }

    public void Enter()
    {
        if (IsActive)
        {
            throw new InvalidOperationException("Camp is already active.");
        }

        IsActive = true;
        CampSpellActivities.ResetParty(Party.Members);
    }

    public void Exit()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Camp is not active.");
        }

        CampSpellActivities.ResetParty(Party.Members);
        IsActive = false;
    }

    public bool RegisterSave()
    {
        SaveCountSinceChallenge++;
        if (SaveCountSinceChallenge < 10)
        {
            return false;
        }

        SaveCountSinceChallenge = 0;
        return true;
    }
}
