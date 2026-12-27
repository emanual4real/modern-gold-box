namespace PoolOfRadiance.Core.Characters;

/// <summary>
/// The class and race tables of Pool of Radiance, read from the data segment images in POOLVARS.PAS (the tables are
/// overlays on those bytes, so each is named by its DS address). Classes are indexed as <see cref="CharacterClass"/>.
/// </summary>
public static class ClassTables
{
    /// <summary>POOLVARS.PAS:2080-2088, RaceAgeBrackets: per race (row 0 unused), the ages above which a character is
    /// a young adult, middle aged, old and venerable (four brackets; the fifth is the last age).</summary>
    public static IReadOnlyList<IReadOnlyList<int>> AgeBrackets { get; } =
    [
        [],
        [50, 150, 250, 350, 450],
        [175, 550, 875, 1200, 1600],
        [90, 300, 450, 600, 750],
        [40, 100, 175, 250, 325],
        [33, 68, 101, 144, 199],
        [15, 30, 45, 60, 80],
        [20, 40, 60, 90, 120],
    ];

    /// <summary>POOLVARS.PAS:2091-2108, ClassAbilityMinimums: per class combination, Strength to Charisma.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> ClassMinimums { get; } =
    [
        [6, 6, 9, 0, 0, 0],
        [0, 0, 12, 0, 0, 15],
        [9, 0, 6, 6, 7, 0],
        [13, 9, 12, 0, 9, 17],
        [0, 13, 14, 0, 14, 0],
        [0, 9, 6, 6, 0, 0],
        [6, 6, 0, 9, 0, 0],
        [15, 0, 15, 15, 11, 0],
        [9, 0, 9, 0, 0, 0],
        [9, 9, 9, 0, 0, 0],
        [0, 13, 14, 0, 14, 0],
        [0, 9, 9, 0, 0, 0],
        [0, 0, 9, 9, 0, 0],
        [9, 9, 0, 0, 0, 0],
        [9, 0, 0, 9, 0, 0],
        [9, 9, 0, 9, 0, 0],
        [0, 9, 0, 9, 0, 0],
    ];

    /// <summary>POOLVARS.PAS:981-986, ClassHitDiceCount.</summary>
    public static IReadOnlyList<byte> HitDiceCount { get; } = [1, 1, 1, 1, 2, 1, 1, 2];

    /// <summary>DS:08BE, ClassHitDieSides (the monk's is the byte at DS:08C5).</summary>
    public static IReadOnlyList<byte> HitDieSides { get; } = [8, 8, 10, 10, 8, 4, 6, 4];

    /// <summary>DS:05DE, ClassTrainingBits: the bits of the training hall's mask that train each class.</summary>
    public static IReadOnlyList<byte> TrainingClassBits { get; } = [2, 2, 8, 10, 10, 1, 4, 6];

    /// <summary>POOLVARS.PAS:939, ClassItemBits.</summary>
    public static IReadOnlyList<byte> ItemBits { get; } = [2, 16, 8, 64, 128, 1, 4, 32];

    /// <summary>DS:3C7C, ClassThac0Table: per class 0..7, per level 0..10; 60 less the THAC0.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> ToHit { get; } =
    [
        [40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46],
        [40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46],
        [40, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49],
        [40, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49],
        [40, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49],
        [40, 40, 40, 40, 40, 40, 41, 41, 41, 41, 41],
        [40, 40, 40, 40, 40, 41, 41, 41, 41, 44, 44],
        [40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46],
    ];

    /// <summary>DS:3CF4, ThiefSkillTable: per thief level 0..9, the eight skills. The source declares levels 0..8; level
    /// 9, which a thief can train to, is the bytes that follow (the first row of ThiefRaceTable).</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> ThiefByLevel { get; } =
    [
        [11, 10, 1, 2, 3, 4, 6, 7],
        [30, 25, 20, 15, 10, 10, 85, 0],
        [35, 29, 25, 21, 15, 10, 86, 0],
        [40, 33, 30, 27, 20, 15, 87, 0],
        [45, 37, 35, 33, 25, 15, 88, 20],
        [50, 42, 40, 40, 31, 20, 90, 25],
        [55, 47, 45, 47, 37, 20, 92, 30],
        [60, 52, 50, 55, 43, 25, 94, 35],
        [65, 57, 55, 62, 49, 25, 96, 40],
        [70, 62, 60, 70, 56, 30, 98, 45],
    ];

    /// <summary>DS:3D3C, ThiefRaceTable: per race 0..7, the eight skills.</summary>
    public static IReadOnlyList<IReadOnlyList<sbyte>> ThiefByRace { get; } =
    [
        [70, 62, 60, 70, 56, 30, 98, 45],
        [0, 10, 15, 0, 0, 0, -10, -5],
        [5, -5, 0, 5, 10, 5, 0, 0],
        [0, 5, 10, 5, 5, 10, -15, 0],
        [10, 0, 0, 0, 5, 0, 0, 0],
        [5, 5, 5, 10, 15, 5, -15, -5],
        [-5, 5, 5, 0, 0, 5, 5, -10],
        [0, 0, 0, 0, 0, 0, 0, 0],
    ];

    /// <summary>DS:3D4F, ThiefDexTable: per dexterity 0..19, the first five skills. The rows below 9 and row 19 are
    /// the neighbouring tables' bytes, as the game reads them.</summary>
    public static IReadOnlyList<IReadOnlyList<sbyte>> ThiefByDexterity { get; } =
    [
        [5, 10, 5, 0, 0],
        [0, 5, 10, 5, 5],
        [10, -15, 0, 10, 0],
        [0, 0, 5, 0, 0],
        [0, 5, 5, 5, 10],
        [15, 5, -15, -5, -5],
        [5, 5, 0, 0, 5],
        [5, -10, 0, 0, 0],
        [0, 0, 0, 0, 0],
        [-15, -10, -10, -20, -10],
        [-19, -5, -10, -15, -5],
        [-5, 0, -5, -10, 0],
        [0, 0, 0, -5, 0],
        [0, 0, 0, 0, 0],
        [0, 0, 0, 0, 0],
        [0, 0, 0, 0, 0],
        [0, -5, 0, 0, 0],
        [5, 10, 0, 5, 5],
        [10, 15, 5, 10, 10],
        [15, 20, 10, 12, 12],
    ];

    /// <summary>DS:3DA3, RaceAbilityLimits: per race 0..7 (row 0 unused). Strength minimum, maximum and exceptional
    /// maximum as (male, female) pairs, then (minimum, maximum) of Intelligence, Wisdom, Dexterity, Constitution and Charisma.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> RaceLimits { get; } =
    [
        [0, 5, 10, 0, 5, 5, 10, 15, 5, 10, 10, 15, 20, 10, 12, 12],
        [8, 8, 18, 17, 99, 0, 3, 18, 3, 18, 3, 17, 12, 19, 3, 16],
        [3, 3, 18, 16, 75, 0, 8, 18, 3, 18, 7, 19, 6, 18, 8, 18],
        [6, 6, 18, 15, 50, 0, 7, 18, 3, 18, 3, 18, 8, 18, 3, 18],
        [3, 3, 18, 17, 90, 0, 4, 18, 3, 18, 6, 18, 6, 18, 3, 18],
        [6, 6, 17, 14, 0, 0, 6, 18, 3, 17, 8, 18, 10, 19, 3, 18],
        [6, 6, 18, 18, 99, 75, 3, 17, 3, 14, 3, 17, 13, 19, 3, 12],
        [3, 3, 18, 18, 100, 50, 3, 18, 3, 18, 3, 18, 3, 18, 3, 18],
    ];

    /// <summary>DS:3E17, RaceClassChoices: per race 1..7 (row 0 empty), the classes offered in menu order.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> RaceClassChoices { get; } =
    [
        [],
        [2, 6, 14],
        [2, 5, 6, 13, 14, 15, 16],
        [2, 6, 14],
        [0, 2, 5, 6, 8, 9, 11, 13, 14, 15, 16],
        [2, 6, 14],
        [0, 2, 6, 8, 12, 14],
        [0, 2, 5, 6],
    ];

    /// <summary>DS:3FE7, ClassAlignmentChoices: per class combination 0..16, the alignments offered in menu order.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> ClassAlignmentChoices { get; } =
    [
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [1, 3, 4, 5, 7],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [1, 2, 3, 4, 5, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
        [1, 2, 3, 4, 5, 7, 8],
        [1, 2, 3, 4, 5, 7, 8],
        [1, 2, 3, 4, 5, 7, 8],
    ];

    /// <summary>DS:3E5B, StartingAgeTable: per race 0..7 (row 0 unused), per single class 0..6: base years, dice, sides.</summary>
    public static IReadOnlyList<IReadOnlyList<(int Base, byte Count, byte Sides)>> StartingAges { get; } =
    [
        [],
        [(250, 2, 20), (0, 0, 0), (40, 5, 4), (0, 0, 0), (0, 0, 0), (0, 0, 0), (75, 3, 6)],
        [(650, 10, 10), (0, 0, 0), (130, 5, 6), (0, 0, 0), (0, 0, 0), (150, 5, 6), (100, 5, 6)],
        [(300, 3, 12), (0, 0, 0), (60, 5, 4), (0, 0, 0), (0, 0, 0), (100, 2, 12), (80, 5, 4)],
        [(40, 2, 4), (0, 0, 0), (22, 3, 4), (0, 0, 0), (0, 0, 0), (30, 2, 8), (22, 3, 8)],
        [(0, 0, 0), (0, 0, 0), (20, 3, 4), (0, 0, 0), (0, 0, 0), (0, 0, 0), (40, 2, 4)],
        [(20, 1, 4), (0, 0, 0), (13, 1, 4), (0, 0, 0), (0, 0, 0), (0, 0, 0), (20, 2, 4)],
        [(18, 1, 4), (18, 1, 4), (15, 1, 4), (17, 1, 4), (20, 1, 4), (24, 2, 4), (18, 1, 4)],
    ];

    /// <summary>DS:408E, ConstitutionHitPointTable: per constitution 0..18.</summary>
    public static IReadOnlyList<sbyte> ConstitutionHitPoints { get; } = [8, 0, 0, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 2, 2];

    /// <summary>DS:40BD, ClericSlotTable: per cleric level 0..9, the slots of spell levels 1..3.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> ClericSlots { get; } =
    [
        [255, 255, 255],
        [255, 255, 255],
        [2, 0, 0],
        [2, 1, 0],
        [3, 2, 0],
        [3, 3, 1],
        [3, 3, 2],
        [0, 0, 0],
        [0, 0, 0],
        [0, 0, 0],
    ];

    /// <summary>DS:41D5, MageSlotTable: per magic-user level 0..9, the slots of spell levels 1..3.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> MagicUserSlots { get; } =
    [
        [255, 255, 255],
        [255, 255, 255],
        [2, 0, 0],
        [2, 1, 0],
        [3, 2, 0],
        [4, 2, 1],
        [4, 2, 2],
        [0, 0, 0],
        [0, 0, 0],
        [0, 0, 0],
    ];

    /// <summary>DS:4263, StartingGoldDice: per class 0..7, dice and sides.</summary>
    public static IReadOnlyList<IReadOnlyList<byte>> StartingGoldDice { get; } =
    [
        [3, 6],
        [3, 6],
        [5, 4],
        [5, 4],
        [5, 4],
        [2, 4],
        [2, 6],
        [5, 4],
    ];

    /// <summary>DS:426E, SavingThrowTable: per class 0..7, per level 0..8, the five saving throws.</summary>
    public static IReadOnlyList<IReadOnlyList<IReadOnlyList<byte>>> SavingThrows { get; } =
    [
        [
            [4, 2, 6, 5, 4],
            [10, 13, 14, 16, 15],
            [10, 13, 14, 16, 15],
            [10, 13, 14, 16, 15],
            [9, 12, 13, 15, 14],
            [9, 12, 13, 15, 14],
            [9, 12, 13, 15, 14],
            [7, 10, 11, 13, 12],
            [7, 10, 11, 13, 12],
        ],
        [
            [7, 10, 11, 13, 12],
            [10, 13, 14, 16, 15],
            [10, 13, 14, 16, 15],
            [10, 13, 14, 16, 15],
            [9, 12, 13, 15, 14],
            [9, 12, 13, 15, 14],
            [9, 12, 13, 15, 14],
            [7, 10, 11, 13, 12],
            [7, 10, 11, 13, 12],
        ],
        [
            [7, 10, 11, 13, 12],
            [14, 15, 16, 17, 17],
            [14, 15, 16, 17, 17],
            [13, 14, 15, 16, 16],
            [13, 14, 15, 16, 16],
            [11, 12, 13, 13, 14],
            [11, 12, 13, 13, 14],
            [10, 11, 12, 12, 13],
            [10, 11, 12, 12, 13],
        ],
        [
            [8, 9, 10, 9, 11],
            [14, 15, 16, 17, 17],
            [14, 15, 16, 17, 17],
            [13, 14, 15, 16, 16],
            [13, 14, 15, 16, 16],
            [11, 12, 13, 13, 14],
            [11, 12, 13, 13, 14],
            [10, 11, 12, 12, 13],
            [10, 11, 12, 12, 13],
        ],
        [
            [8, 9, 10, 9, 11],
            [14, 15, 16, 17, 17],
            [14, 15, 16, 17, 17],
            [13, 14, 15, 16, 16],
            [13, 14, 15, 16, 16],
            [11, 12, 13, 13, 14],
            [11, 12, 13, 13, 14],
            [10, 11, 12, 12, 13],
            [10, 11, 12, 12, 13],
        ],
        [
            [8, 9, 10, 9, 11],
            [14, 13, 11, 15, 12],
            [14, 13, 11, 15, 12],
            [14, 13, 11, 15, 12],
            [14, 13, 11, 15, 12],
            [14, 13, 11, 15, 12],
            [13, 11, 9, 13, 10],
            [13, 11, 9, 13, 10],
            [13, 11, 9, 13, 10],
        ],
        [
            [13, 11, 9, 13, 10],
            [13, 12, 14, 16, 15],
            [13, 12, 14, 16, 15],
            [13, 12, 14, 16, 15],
            [13, 12, 14, 16, 15],
            [12, 11, 12, 15, 13],
            [12, 11, 12, 15, 13],
            [12, 11, 12, 15, 13],
            [12, 11, 12, 15, 13],
            [11, 10, 10, 14, 11],
        ],
        [
            [11, 10, 10, 14, 11],
            [13, 12, 14, 16, 15],
            [13, 12, 14, 16, 15],
            [13, 12, 14, 16, 15],
            [13, 12, 14, 16, 15],
            [12, 11, 12, 15, 13],
            [12, 11, 12, 15, 13],
            [12, 11, 12, 15, 13],
            [12, 11, 12, 15, 13],
        ],
    ];

    /// <summary>DS:31FA, SpellTable: the class (0 cleric, 1 magic-user) and level of spells 1..56; entry 0 is unused.</summary>
    public static IReadOnlyList<(sbyte Class, sbyte Level)> Spells { get; } =
    [
        (0, 0), (0, 1), (0, 1), (0, 1), (0, 1), (0, 1), (0, 1), (0, 1),
        (0, 1), (1, 1), (1, 1), (1, 1), (1, 1), (1, 1), (1, 1), (1, 1),
        (1, 1), (1, 1), (1, 1), (1, 1), (1, 1), (1, 1), (0, 2), (0, 2),
        (0, 2), (0, 2), (0, 2), (0, 2), (0, 2), (1, 2), (1, 2), (1, 2),
        (1, 2), (1, 2), (1, 2), (1, 2), (0, 3), (0, 3), (0, 3), (0, 3),
        (0, 3), (0, 3), (0, 3), (0, 3), (0, 3), (1, 3), (1, 3), (1, 3),
        (1, 3), (1, 3), (1, 3), (1, 3), (1, 3), (1, 3), (1, 3), (1, 3),
        (0, 7),
    ];
}
