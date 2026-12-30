using ModernGoldBox.Core;

namespace PoolOfRadiance.Core.Characters;

/// <summary>What a monster is given when it joins the party (OVL17.PAS:398-530, LoadMonster and AddMonsterToParty).</summary>
public static class PoolCompanions
{
    // POOLVARS.PAS:998-1001, FigureBankTable: eight heads for each sex, then five bodies for each sex of the
    // cleric, magic-user, thief and other class groups.
    private static readonly byte[] Heads = [1, 2, 3, 4, 5, 8, 11, 12, 6, 7, 9, 10, 13, 14, 6, 7];
    private static readonly byte[] ClericBodies = [2, 4, 2, 4, 2, 2, 4, 8, 2, 4];
    private static readonly byte[] MagicUserBodies = [1, 3, 4, 5, 6, 7, 9, 11, 7, 9];
    private static readonly byte[] ThiefBodies = [2, 2, 2, 2, 2, 8, 10, 12, 8, 10];
    private static readonly byte[] OtherBodies = [6, 6, 6, 6, 6, 8, 10, 8, 10, 8];

    // OVL17.PAS:416-427: the middle color pair is fixed.
    private const byte FixedColors = 0xC4;
    private const int FixedColorPair = 3;

    /// <summary>What every loaded monster gets: the figure's size by race and random icon colors (LoadMonster).</summary>
    public static void Color(PoolCharacter monster, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(monster);
        ArgumentNullException.ThrowIfNull(random);
        // OVL17.PAS:421-424: a race of 0, a monster, keeps the record's size.
        if (monster.Race != Race.Monster)
        {
            monster.IconSize = monster.Race is Race.Dwarf or Race.Gnome or Race.Halfling ? (byte)1 : (byte)2;
        }
        for (var pair = 0; pair < monster.IconColors.Length; pair++)
        {
            if (pair == FixedColorPair)
            {
                monster.IconColors[pair] = FixedColors;
                continue;
            }
            var roll = random.Next(1, 6);
            monster.IconColors[pair] = (byte)(roll + ((roll + 8) << 4));
        }
    }

    /// <summary>
    /// True when the monster's values are ones a party member can have, which the sheet and a saved game need. A fight
    /// takes any monster.
    /// </summary>
    public static bool CanJoin(PoolCharacter monster)
    {
        ArgumentNullException.ThrowIfNull(monster);
        // OVL17.PAS:488-530, AddMonsterToParty, takes any record; New Phlan's acolyte has the monsters' race.
        return Enum.IsDefined(monster.Race) && Enum.IsDefined(monster.Classes) &&
            Enum.IsDefined(monster.Sex) && Enum.IsDefined(monster.Alignment) && monster.IconHead <= 13 &&
            monster.IconBody <= 31;
    }

    /// <summary>Rolls the icon colors, the tag and the portrait of a monster that joins the party.</summary>
    public static void Dress(PoolCharacter monster, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(monster);
        ArgumentNullException.ThrowIfNull(random);
        Color(monster, random);
        monster.RandomTag = (byte)random.Next(0, 255);
        // SOURCE DEFECT: OVL17.PAS:497-513 writes past its four-entry array for a monster of more than four
        // classes; C# keeps them all.
        var classes = Enumerable.Range(0, (int)CharacterClass.Monk).Where(index => monster.ClassLevels[index] > 0).ToList();
        if (classes.Count == 0)
        {
            classes.Add((int)CharacterClass.Fighter);
        }
        var sex = monster.Sex == Sex.Female ? 1 : 0;
        var bodies = (CharacterClass)classes[random.Next(1, classes.Count) - 1] switch
        {
            CharacterClass.Cleric => ClericBodies,
            CharacterClass.MagicUser => MagicUserBodies,
            CharacterClass.Thief => ThiefBodies,
            _ => OtherBodies,
        };
        monster.Body = bodies[(sex * 5) + random.Next(1, 5) - 1];
        monster.Head = Heads[(sex * 8) + random.Next(1, 8) - 1];
    }
}
