using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// cbtacts.pas:1353-1411 AnimateMissile: the moving icon, frame count,
/// pace (milliseconds per blit) and sound for a weapon's item type.
/// </summary>
public sealed class CombatMissilePresentationResolver
{
    public CombatMissilePresentation Resolve(
        CombatWeaponProfile? weapon,
        byte direction) =>
        Resolve(weapon?.ItemType, direction);

    public CombatMissilePresentation Resolve(
        ItemTypeId? itemType,
        byte direction)
    {
        var type = itemType?.Value;
        if (type is 5 or 7 or 12 or 30)
        {
            return new(
                checked((byte)(
                    13 +
                    ((direction & 1) == 0
                        ? direction % 4
                        : 1))),
                KrynnSoundCommands.Missile,
                1,
                10,
                direction is 5 or 7);
        }
        if (type is 2 or 3 or 6)
        {
            return new(
                16,
                KrynnSoundCommands.Miss,
                4,
                50);
        }
        if (itemType ==
                KnownItemTypes.HolyWaterVial ||
            type == 55)
        {
            return new(
                17,
                KrynnSoundCommands.ThrownMissile,
                4,
                50);
        }
        if (type is 28 or 29 ||
            itemType == KnownItemTypes.Hoopak)
        {
            return new(
                21,
                KrynnSoundCommands.ThrownMissile,
                2,
                10);
        }
        return new(
            20,
            KrynnSoundCommands.Miss,
            2,
            20);
    }
}
