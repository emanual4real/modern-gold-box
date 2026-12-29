using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The effect lists and texts of Pool of Radiance, in the game's own affect numbers.</summary>
public static class PoolEffectTables
{
    // OVL24.PAS:145-328, RunAffectHooks: the affects of each kind of hook, in order. The kinds are the shared conditions.
    private static readonly byte[][] Hooks =
    [
        [0x7E],
        [0x3F, 0x25, 0x19, 0x47],
        [0x55, 0x56, 0x57, 0x44, 0x4F, 0x50, 0x4C, 0x49, 0x4D],
        [0x40, 0x41, 0x42, 0x43, 0x44, 0x45, 0x46, 0x4F, 0x55, 0x56, 0x57],
        [0x1D, 0x03, 0x06],
        [0x1C, 0x29, 0x68, 0x78, 0x65, 0x73, 0x74, 0x77, 0x7B, 0x60, 0x5E, 0x3C, 0x7A, 0x75],
        [0x71, 0x3D, 0x7A, 0x3C, 0x5B, 0x0A, 0x14, 0x69, 0x6A, 0x70, 0x72, 0x76, 0x11, 0x5D, 0x65, 0x1C],
        [0x33, 0x34, 0x35, 0x1F],
        [0x63, 0x51, 0x52, 0x59, 0x48, 0x38],
        [0x69, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F, 0x70, 0x7C, 0x7D],
        [0x01, 0x02, 0x21, 0x24, 0x31, 0x03, 0x06, 0x12, 0x1A],
        [0x21, 0x11, 0x08, 0x09, 0x2D, 0x2E, 0x1E],
        [0x08, 0x09, 0x0A, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x3D, 0x6F, 0x7D, 0x5A, 0x61],
        [0x63, 0x64, 0x67, 0x4B, 0x4A],
        [0x53, 0x54, 0x58, 0x79],
        [0x15, 0x1E, 0x4A, 0x4B, 0x0B],
        [0x19, 0x47, 0x25, 0x2F, 0x30, 0x59],
        [0x01, 0x02, 0x0B],
        [0x27, 0x2A, 0x3A],
        [0x62, 0x17, 0x48, 0x38, 0x0B],
    ];

    private const int AttackerDamageHook = 4;

    // POOLVARS.PAS, DeathAffects: the sixteen affects RemoveDeathAffects takes away (OVL24.PAS:533-540).
    private static readonly byte[] DeathAffects =
        [0x07, 0x0B, 0x1E, 0x1F, 0x20, 0x33, 0x34, 0x35, 0x36, 0x3A, 0x3B, 0x5F, 0x62, 0x89, 0x4A, 0x4B];

    public static EffectTables Tables { get; } = new()
    {
        // DECIDED (user, 2026-12-27): the ranger's bonus, which this game's lists (OVL24.PAS:145-328) have no affect for,
        // runs with an attacker's damage, as in DKK.
        Conditions = Hooks
            .Select((list, kind) => (Kind: (byte)kind, Effects: list.Select(Id)
                .Concat(kind == AttackerDamageHook ? [(byte)EffectKind.RangerBonusDamage] : []).ToArray()))
            .ToDictionary(entry => entry.Kind, entry => entry.Effects),
        // $89, the spiritual hammer item's own, is not a number of a creature's effect.
        EndAtZeroHitPoints = [.. DeathAffects.Select(Id).Where(id => id != 0)],

        // OVL24.PAS:92-135, RunAffectHook: Silence and the two radius protections reach one square, Prayer six.
        AuraRanges = new Dictionary<byte, byte> { [Id(0x15)] = 1, [Id(0x2D)] = 1, [Id(0x2E)] = 1, [Id(0x31)] = 6 },

        // Pool of Radiance has no magic resistance byte, so nothing is ever resisted by it.
        NotStoppedByResistance = [],
        AbilityAfterRemoval = new Dictionary<byte, int[]>(),

        // OVL24.PAS:644-704, DealDamage, and RES12.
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

    /// <summary>The words of the handlers the games share, as Pool of Radiance has them (OVL12.PAS).</summary>
    // The texts of effects this game does not have are left empty.
    public static EffectHandlerTexts HandlerTexts { get; } = new()
    {
        Unaffected = "is Unaffected",
        LostSpell = "lost a spell",
        FullyHealed = "is fully healed",
        PartiallyHealed = "is partially healed",
        Silenced = "is silenced",
        Coughing = "is coughing",
        FightingSnakes = "",
        GainsItem = "Gains an item",
        LostImage = "lost an image",
        AvoidsIt = "Avoids it",
        ReflectsSpell = "",
        RunsAway = "",
        Confused = "",
        Berserk = "",
        Enraged = "",
        Ages = "ages",
        Terrified = "",
        EvilStench = "",
        AffectedByStench = "",
        Paralyzed = "is Paralyzed",
        Poisoned = "is Poisoned",
        Zapped = "",
        PoisonCollapse = "collapses from poison",
    };

    /// <summary>The shared number of one of the game's affects.</summary>
    public static byte Id(byte number) => (byte)PoolMagicIds.ToEffectKind(number);
}
