using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationDoorCommandService
{
    private readonly PickLockCommand pickLock;
    private readonly BashDoorCommand bashDoor;
    private readonly KnockCommand knock;
    private readonly ExplorationMapState map;

    public ExplorationDoorCommandService(
        PickLockCommand pickLock,
        BashDoorCommand bashDoor,
        KnockCommand knock,
        ExplorationMapState map)
    {
        this.pickLock = pickLock ??
            throw new ArgumentNullException(nameof(pickLock));
        this.bashDoor = bashDoor ??
            throw new ArgumentNullException(nameof(bashDoor));
        this.knock = knock ??
            throw new ArgumentNullException(nameof(knock));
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
            result.Rolls,
            result.ClearsBashChoice);
    }

    public DoorActionResult Knock(Party party)
    {
        var result = knock.Execute(party);
        if (result.Opened)
        {
            map.OpenBarrierAhead();
        }

        return new(
            result.Opened,
            result.Caster?.Value,
            []);
    }

    public ExplorationMovementDecision DecideMovement(
        Party party,
        byte movementLock,
        bool bashAllowed,
        bool pickAllowed,
        bool knockAllowed)
    {
        return ExplorationMovementPolicy.Decide(
            party,
            movementLock,
            map.GetBarrierType(),
            bashAllowed,
            pickAllowed,
            knockAllowed);
    }
}
