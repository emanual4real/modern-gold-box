using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatMissilePresentationResolver
{
    public CombatMissilePresentation Resolve(
        CombatWeaponProfile? weapon,
        byte direction)
    {
        var type = weapon?.ItemType?.Value;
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
                0.01,
                direction is 5 or 7);
        }
        if (type is 2 or 3 or 6)
        {
            return new(
                16,
                KrynnSoundCommands.Miss,
                4,
                0.05);
        }
        if (weapon?.ItemType ==
                KnownItemTypes.HolyWaterVial ||
            type == 55)
        {
            return new(
                17,
                KrynnSoundCommands.ThrownMissile,
                4,
                0.05);
        }
        if (type is 28 or 29 ||
            weapon?.ItemType == KnownItemTypes.Hoopak)
        {
            return new(
                21,
                KrynnSoundCommands.ThrownMissile,
                2,
                0.01);
        }
        return new(
            20,
            KrynnSoundCommands.Miss,
            2,
            0.02);
    }
}
