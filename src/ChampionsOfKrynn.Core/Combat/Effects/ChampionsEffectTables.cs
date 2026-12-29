using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>
/// The effect lists and texts of Champions of Krynn, for the shared effect engine. The lists are written with the source's own numbers
/// and translated once to the unified ones.
/// </summary>
public static class ChampionsEffectTables
{
    // fxengine.pas:371-473 TriggerEffectsWithCondition: the effects each condition fires, in order (0, 22 and 23 fire none).
    private static readonly Dictionary<byte, byte[]> Conditions = Translate(new()
    {
        // DECIDED (user, 2026-12-25): 120 (Highlighted, condition 11) and 121 (Invisible to Animals, conditions 1 and 16) are the
        // port's CoK numbers for DQK's Faerie Fire and Invisibility to Animals effects.
        [1] = [37, 25, 121],
        [2] = [88, 87, 86, 81, 69, 64, 65],
        [3] = [69, 64, 65, 81, 86, 87],
        [4] = [7, 29, 124, 75, 105, 114, 115, 117],
        [5] = [59, 28, 41, 100, 103, 93, 101, 112],
        [6] = [71, 59, 61, 10, 20, 102, 17, 28, 98, 73, 63],
        // DECIDED (user, 2026-12-24): 125 is the port's CoK number for DKK's Entangled (MG-1: CoK magic.pas:2079-2088 is
        // empty); DKK gdconsts.pas fires it under condition 7.
        [7] = [51, 52, 53, 31, 3, 27, 125],
        [8] = [82, 89, 56],
        [9] = [71, 116, 92, 59, 95, 96, 97, 98, 99, 18, 63],
        [10] = [7, 118, 119, 57, 1, 2, 33, 36, 49, 26, 75],
        [11] = [123, 33, 120, 17, 8, 9, 45, 46, 30],
        [12] = [94, 8, 9, 10, 17, 20, 33, 36, 45, 46, 49, 61, 99, 50, 54],
        [13] = [68, 67, 13, 32, 70],
        [14] = [6, 85, 84, 83, 78, 74, 4, 90, 104],
        // DECIDED (user, 2026-12-25): 122 is the port's CoK number for DQK's Feeblemind.
        [15] = [79, 76, 72, 66, 48, 21, 30, 11, 77, 122],
        [16] = [25, 121, 37, 47, 89],
        [17] = [1, 2, 11],
        [18] = [39, 42],
        [19] = [23, 56, 11],
        [20] = [50, 54],
        [21] = [35],
        [24] = [82],
    });

    public static EffectTables Tables { get; } = new()
    {
        Conditions = Conditions,

        // gdconsts.pas:311, read by RemoveEffectsHp0 (fxengine.pas:687-697).
        EndAtZeroHitPoints = Unified([3, 11, 21, 23, 27, 30, 31, 51, 52, 53, 91, 106, 107, 111, 118, 119, 125]),

        // fxengine.pas:320-327 TriggerEffect: Silence, Protection from Evil and from Good 10' radius, and Prayer.
        AuraRanges = new Dictionary<byte, byte>
        {
            [(byte)EffectKind.Silence] = 1,
            [(byte)EffectKind.ProtectionFromEvilRadius] = 1,
            [(byte)EffectKind.ProtectionFromGoodRadius] = 1,
            [(byte)EffectKind.Prayer] = 6,
        },

        // fxengine.pas:363 CheckSpellResistance.
        NotStoppedByResistance = Unified([91, 82]),

        // fxengine.pas:299-302 RemoveEffect.
        AbilityAfterRemoval = new Dictionary<byte, int[]>
        {
            [(byte)EffectKind.Friends] = [5],
            [(byte)EffectKind.Enlarge] = [0],
            [(byte)EffectKind.Strength] = [0],
            [(byte)EffectKind.Feebleminded] = [1, 2],
        },
        Texts = new()
        {
            Unaffected = "is Unaffected",
            Cured = "is Cured",
            Killed = "is killed",
            LostSpell = "lost a spell",
            GoesDown = "Goes Down",
            DyingSuffix = ", and is Dying",
            TakesPrefix = "takes ",
            PointsOfDamage = " points of damage ",
            OnePointOfDamage = "takes 1 point of damage ",
            FromFire = "from Fire",
            FromCold = "from Cold",
            FromElectricity = "from Electricity",
            FromAcid = "from Acid",
            FromMagic = "from Magic",
        },
    };

    /// <summary>The texts of the handlers DKK has too (effhndlr.pas).</summary>
    public static EffectHandlerTexts HandlerTexts { get; } = new()
    {
        Unaffected = "is unaffected",
        LostSpell = "lost a spell",
        FullyHealed = "is fully healed",
        PartiallyHealed = "is partially healed",
        Silenced = "is silenced",
        Coughing = "is coughing",
        FightingSnakes = "is fighting with snakes",
        GainsItem = "Gains an item",
        LostImage = "lost an image",
        AvoidsIt = "Avoids it",
        ReflectsSpell = "reflects the spell",
        RunsAway = "runs away",
        Confused = "is confused",
        Berserk = "goes berserk",
        Enraged = "is enraged",
        Ages = "ages",
        Terrified = "is terrified",
        EvilStench = "emits an evil stench",
        AffectedByStench = "is affected",
        Paralyzed = "is Paralyzed",
        Poisoned = "is Poisoned",
        Zapped = "gets zapped",
        PoisonCollapse = "collapses from poison",
        Immolates = "immolates",
    };

    private static byte[] Unified(byte[] numbers) => [.. numbers.Select(number => (byte)ChampionsMagicIds.ToEffectKind(number))];

    private static Dictionary<byte, byte[]> Translate(Dictionary<byte, byte[]> lists) =>
        lists.ToDictionary(entry => entry.Key, entry => Unified(entry.Value));
}
