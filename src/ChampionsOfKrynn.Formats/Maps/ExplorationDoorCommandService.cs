using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationDoorCommandService
{
    private readonly PickLockCommand pickLock;
    private readonly BashDoorCommand bashDoor;
    private readonly ExplorationMapState map;

    public ExplorationDoorCommandService(
        PickLockCommand pickLock,
        BashDoorCommand bashDoor,
        ExplorationMapState map)
    {
        this.pickLock = pickLock ??
            throw new ArgumentNullException(nameof(pickLock));
        this.bashDoor = bashDoor ??
            throw new ArgumentNullException(nameof(bashDoor));
        this.map = map ?? throw new ArgumentNullException(nameof(map));
    }

    public DoorActionResult PickLock(Party party)
    {
        var result = pickLock.Execute(party);
        if (result.Opened)
        {
            map.OpenBarrierAhead();
        }

        return new(
            result.Opened,
            result.SuccessfulCharacter?.Value,
            result.Rolls);
    }

    public DoorActionResult BashDoor(
        Party party,
        bool heldBarrier)
    {
        var result = bashDoor.Execute(party, heldBarrier);
        if (result.Opened)
        {
            map.OpenBarrierAhead();
        }

        return new(
            result.Opened,
            result.SuccessfulCharacter?.Value,
            result.Rolls);
    }
}
