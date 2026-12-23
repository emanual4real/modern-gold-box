using Krynn.Core.Moons;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

public static class CasterLevelRules
{
    /// <summary>
    /// The source of the moons that adjust a robed mage's caster level, as the
    /// source reads GDVars.zone0 from anywhere (charhlp.pas:1501-1508). The
    /// camp session sets it when it takes a world; null (a test with no
    /// world) applies no moon.
    /// </summary>
    public static IRobeMoonSource? MoonSource { get; set; }

    public static int Calculate(
        Character character,
        SpellDefinition spell,
        sbyte mageRobeAdjustment = 0,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(spell);
        var result = CalculateCore(
            character,
            spell.CastClass,
            mageRobeAdjustment);
        return usedItem && spell.CastClass != 4 ? 6 : result;
    }

    private static int CalculateCore(
        Character character,
        byte castClass,
        sbyte mageRobeAdjustment)
    {
        var cleric = character.Progression.EffectiveLevel(0);
        var mage = character.Progression.EffectiveLevel(5);
        var knight = character.Progression.EffectiveLevel(7);
        var ranger = character.Progression.EffectiveLevel(4);
        if (cleric == 0 && mage == 0 &&
            knight < 9 && ranger < 8)
        {
            return 6;
        }

        return castClass switch
        {
            0 or 2 => Math.Max(cleric, knight - 8),
            1 => Math.Max(0, ranger - 7),
            3 => Math.Max(
                mage +
                    (character.Progression.ClassLevels[5] > 0 &&
                        character.Identity.RobeOrder > 0
                            ? mageRobeAdjustment + MoonAdjustment(character, mage)
                            : 0),
                ranger - 8),
            4 => 12,
            _ => throw new ArgumentOutOfRangeException(
                nameof(castClass)),
        };
    }

    // PORT DEFECT (fix): CoK's port never applied the moon of the mage's robe order to
    // its caster level, although charhlp.pas:1501-1508 does (phase 0 one level
    // less, phase 2 one more above mage level 5). User decision 2026-12-23: wire it in.
    private static int MoonAdjustment(Character character, int mage)
        => MoonSource is { } world
            ? RobeRules.CasterLevelAdjustment(
                world.RobeMoonPhase(character.Identity.RobeOrder),
                character.Progression.ClassLevels[5])
            : 0;
}
