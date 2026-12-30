using Krynn.Core.Characters;
using ModernGoldBox.Core.Exploration;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Exploration;

public static class LockedDoorPolicy
{
    public static DoorOptions GetOptions(
        Party party,
        byte barrierType,
        bool bashAllowed,
        bool pickAllowed,
        bool knockAllowed)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (barrierType is not (2 or 3))
        {
            throw new ArgumentOutOfRangeException(
                nameof(barrierType),
                barrierType,
                "Locked-door options require barrier type 2 or 3.");
        }

        return new(
            bashAllowed,
            pickAllowed && party.HasClass((int)CharacterClass.Thief),
            knockAllowed &&
                party.FindMemorizedSpell(new(SpellKind.Knock)) is not null);
    }
}
