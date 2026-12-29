using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The effect lists and texts of Death Knights of Krynn, for the shared effect engine.</summary>
public static class DeathKnightsEffectTables
{
    // gdconsts/fxengine.pas:331-514: the effects each condition fires, in order (conditions 0, 13 and 22-24 fire none).
    private static readonly Dictionary<byte, byte[]> Conditions = new()
    {
        // DECIDED (user, 2026-12-25): 153 (Invisible to Animals) fires after Invisible, as in DQK fxcore.c:204-206, 311-313.
        [1] = [25, 153, 32, 37],
        [2] = [2, 64, 67, 68, 69, 74, 86, 88],
        [3] = [64, 67, 68, 69, 74, 86],
        [4] = [7, 29, 34, 105, 108, 114, 115, 117],
        [5] = [28, 41, 66, 103, 93, 112],
        [6] = [10, 17, 20, 28, 59, 63, 65, 71, 73, 75, 76, 83, 87, 98, 101],
        [7] = [3, 6, 27, 31, 57, 52, 53],
        [8] = [89],
        [9] = [18, 57, 59, 63, 71, 80, 87, 92, 95, 96, 97, 98, 99, 101, 116],
        [10] = [1, 7, 26, 33, 36, 49, 108, 118],
        [11] = [4, 8, 13, 17, 30, 33, 45, 48, 57, 60],
        [12] = [8, 10, 17, 20, 33, 36, 45, 48, 49, 50, 54, 57, 94, 99],
        [14] = [81, 85, 78, 90, 100, 104, 106],
        [15] = [11, 21, 30, 61, 70, 72, 79, 77, 84],
        [16] = [25, 153, 32, 37, 47, 89],
        [17] = [1, 11],
        [18] = [9, 39, 42],
        [19] = [11, 23],
        [20] = [50, 54],
        [21] = [35],
    };

    public static EffectTables Tables { get; } = new()
    {
        Conditions = Conditions,

        // gdconsts.pas:274 hitPointEffectIds.
        EndAtZeroHitPoints = [3, 6, 11, 21, 23, 27, 30, 31, 35, 52, 53, 77, 106, 107, 111, 118],

        // fxengine.pas:TriggerEffect: Silence, Protection from Evil radius, 46 and Prayer.
        AuraRanges = new Dictionary<byte, byte>
        {
            [(byte)EffectKind.Silence] = 1,
            [(byte)EffectKind.ProtectionFromEvilRadius] = 1,
            [(byte)EffectKind.Effect46] = 1,
            [(byte)EffectKind.Prayer] = 6,
        },

        // fxengine.pas:CheckSpellResistance.
        NotStoppedByResistance = [91, 82],

        // fxengine.pas:257-260: Friends works out Charisma, Enlarge and Strength work out Strength.
        AbilityAfterRemoval = new Dictionary<byte, int[]>
        {
            [(byte)EffectKind.Friends] = [5],
            [(byte)EffectKind.Enlarge] = [0],
            [(byte)EffectKind.Strength] = [0],
            [(byte)EffectKind.Feebleminded] = [1, 2],
        },
        Texts = new()
        {
            Unaffected = CombatMessageText.Unaffected,
            Cured = CombatMessageText.Cured,
            Killed = CombatMessageText.Killed,
            LostSpell = CombatMessageText.LostSpell,
            GoesDown = CombatMessageText.GoesDown,
            DyingSuffix = CombatMessageText.DyingSuffix,

            // SOURCE DEFECT: gdconsts.pas:733-747 give the element texts no leading space, so the line reads "damagefrom fire" (and
            // "damage from fire" only for one point, whose text ends in a space); the port keeps the texts as they are.
            TakesPrefix = CombatMessageText.TakesPrefix,
            PointsOfDamage = CombatMessageText.PointsDamage,
            OnePointOfDamage = CombatMessageText.OnePointDamage,
            FromFire = CombatMessageText.FromFire,
            FromCold = CombatMessageText.FromCold,
            FromElectricity = CombatMessageText.FromElectricity,
            FromAcid = CombatMessageText.FromAcid,
            FromMagic = CombatMessageText.FromMagic,
        },
    };

    /// <summary>The texts of the handlers CoK has too.</summary>
    public static EffectHandlerTexts HandlerTexts { get; } = new()
    {
        Unaffected = CombatMessageText.Unaffected,
        LostSpell = CombatMessageText.LostSpell,
        FullyHealed = CombatMessageText.FullyHealed,
        PartiallyHealed = CombatMessageText.PartiallyHealed,
        Silenced = CombatMessageText.Silenced,
        Coughing = CombatMessageText.Coughing,
        FightingSnakes = CombatMessageText.FightingSnakes,
        GainsItem = CombatMessageText.GainsItem,
        LostImage = CombatMessageText.LostImage,
        AvoidsIt = CombatMessageText.AvoidsIt,
        ReflectsSpell = CombatMessageText.ReflectsSpell,
        RunsAway = CombatMessageText.RunsAway,
        Confused = CombatMessageText.Confused,
        Berserk = CombatMessageText.Berserk,
        Enraged = CombatMessageText.Enraged,
        Ages = CombatMessageText.Ages,
        Terrified = CombatMessageText.Terrified,
        EvilStench = CombatMessageText.EvilStench,
        AffectedByStench = CombatMessageText.AffectedName,
        Paralyzed = CombatMessageText.Paralyzed,
        Poisoned = CombatMessageText.Poisoned,
        Zapped = CombatMessageText.Zapped,
        PoisonCollapse = CombatMessageText.PoisonCollapse,
    };
}
