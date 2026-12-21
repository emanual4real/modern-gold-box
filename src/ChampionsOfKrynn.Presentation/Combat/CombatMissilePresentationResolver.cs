using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// cbtacts.pas:1353-1411 AnimateMissile: the moving icon, frame count,
/// pace (milliseconds per blit) and sound for a weapon's item type.
/// Line 1362 first starts soundIds[8] for every missile, then each branch
/// starts its own sound with no wait between them. Starting a sound
/// silences every voice first (SoundDriverPlayer.Program), so only the
/// branch's sound is heard and the resolver gives that one.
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
                direction is 5 or 7,
                // cbtacts.pas:1367-1374: southeast through west use the
                // icon's second half.
                (byte)(direction is >= 3 and <= 6 ? 1 : 0));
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
