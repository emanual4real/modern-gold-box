using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Exploration;

public static class ExplorationMovementPolicy
{
    public static ExplorationMovementDecision Decide(
        Party party,
        byte movementLock,
        byte barrierType,
        bool bashAllowed,
        bool pickAllowed,
        bool knockAllowed)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (movementLock == 255)
        {
            return new(
                MovementDisposition.Locked,
                barrierType);
        }

        if (barrierType == 0)
        {
            return new(
                MovementDisposition.Locked,
                barrierType);
        }

        if (barrierType == 1)
        {
            return new(
                MovementDisposition.Move,
                barrierType);
        }

        return new(
            MovementDisposition.LockedDoor,
            barrierType,
            LockedDoorPolicy.GetOptions(
                party,
                barrierType,
                bashAllowed,
                pickAllowed,
                knockAllowed));
    }

    public static bool IsMoveLock(byte value) => value == 255;
}
