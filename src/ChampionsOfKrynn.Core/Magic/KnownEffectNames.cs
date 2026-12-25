namespace ChampionsOfKrynn.Core.Magic;

// NOOP: no camp screen displays these labels since ChampionsOfKrynn.Console was
// removed; only the developer CLI (DeveloperCommandExecutor) uses them. Kept
// for now; connect to the MonoGame camp display later.
public static class KnownEffectNames
{
    private static readonly IReadOnlyDictionary<byte, string> Names =
        new Dictionary<byte, string>
        {
            [1] = "Bless",
            [2] = "Curse",
            [4] = "Dispel Evil",
            [5] = "Detect Magic",
            [8] = "Protection From Evil",
            [9] = "Protection from Good",
            [10] = "Resist Cold",
            [11] = "Charm Person",
            [12] = "Enlarge",
            [13] = "Reduce",
            [14] = "Friends",
            [16] = "Read Magic",
            [17] = "Shield",
            [19] = "Find Traps",
            [20] = "Resist Fire",
            [21] = "Silence, 15' Radius",
            [22] = "Slow Poison",
            [23] = "Spiritual Hammer",
            [24] = "Detect Invisibility",
            [25] = "Invisibility",
            [27] = "Fumbling",
            [28] = "Mirror Image",
            [29] = "Ray of Enfeeblement",
            [30] = "Stinking Cloud",
            [31] = "Helpless",
            [32] = "Funky--32",
            [33] = "Cause Blindness",
            [34] = "Cause Disease",
            [35] = "Confused",
            [36] = "Bestow Curse",
            [37] = "Blink",
            [38] = "Strength",
            [39] = "Haste",
            [41] = "Protection From Normal Missiles",
            [42] = "Slow",
            [44] = "Cause Disease",
            [45] = "Protection From Evil, 10' Radius",
            [46] = "Protection From Good, 10' Radius",
            [49] = "Prayer",
            [50] = "Hot Fire Shield",
            [51] = "Snake Charm",
            [52] = "Hold Person",
            [53] = "Sleep",
            [54] = "Cold Fire Shield",
            [55] = "Poisoned",
            [59] = "Regenerating",
            [61] = "Fire Resistance",
            [63] = "Minor Globe of Invulnerability",
            [68] = "enfeebled",
            [69] = "invisible to animals",
            [71] = "Invisible",
            [72] = "Camouflaged",
            [73] = "protected from dragon breath",
            [77] = "berserk",
            [89] = "Displaced",
            [120] = "Magically Highlighted",
            [121] = "Invisible to Animals",
            [122] = "Mentally Enfeebled",
        };

    public static IReadOnlyDictionary<byte, string> All => Names;

    public static string? Get(EffectId id) =>
        Names.GetValueOrDefault(id.ChampionsNumber);
}
