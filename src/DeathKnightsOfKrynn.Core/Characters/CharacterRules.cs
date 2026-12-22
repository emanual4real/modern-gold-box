using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>charhlp.pas (DKK): the character rules with no screen: PercentileRoll, HasEffect, EnemyTeam, GetCasterLevel, CanLevelUp, RemoveSpell and AddItemCopy.</summary>
public static class CharacterRules
{
    private const byte StoredFireball = 78;
    private const byte FireballSpell = 47;
    private const int Cleric = 0;
    private const int Ranger = 4;
    private const int Mage = 5;
    private const int Knight = 7;

    /// <summary>charhlp.pas:PercentileRoll (13-): true when <paramref name="percent"/> is above Random(100).</summary>
    public static bool PercentileRoll(byte percent, IRandom random) => percent > random.Next(0, 99);

    /// <summary>charhlp.pas:HasEffect (179-): the creature's first node of the effect, or null.</summary>
    public static Effect? HasEffect(DeathKnightsCharacter character, byte effectId) =>
        character.Effects.FirstOrDefault(effect => effect.Id == effectId);

    /// <summary>charhlp.pas:EnemyTeam (1365-): the other side, 1 for the party's creatures, else 0.</summary>
    public static int EnemyTeam(DeathKnightsCharacter character) => character.Combat.Side == 0 ? 1 : 0;

    /// <summary>
    /// charhlp.pas:GetCasterLevel (1464-): the level the current character casts a spell at. 6 with no casting class (below knight 9 and
    /// ranger 8); by the spell's class: cleric or knight (the higher) for 0 and 2, ranger level less 7 for 1, mage (changed by the moon
    /// for a robed mage) or ranger for 3, 12 for 4. A Stored fireball makes Fireball 15, and an item makes anything but a class 4
    /// spell 6.
    /// </summary>
    /// <param name="moonPhase">The robe order's moon phase (zone0^.ecl[robeOrder + $4CF8]): 0 takes a level off a mage, 2 adds one above level 5.</param>
    // SOURCE DEFECT (C# requirement): charhlp.pas:1471-1496 leave the result unset for a spell class outside 0..4 or a spell outside the
    // table; it is 0 here.
    public static byte GetCasterLevel(DeathKnightsCharacter character, byte spell, byte moonPhase, bool usingItem)
    {
        var levels = character.Progression.ClassLevels;
        var row = SpellTable.Get(spell);
        byte result = 0;
        if (levels[Cleric] == 0 && levels[Mage] == 0 && levels[Knight] < 9 && levels[Ranger] < 8)
        {
            result = 6;
        }
        else if (row is { } info)
        {
            switch (info.CastClass)
            {
                case 0 or 2:
                    result = (byte)Math.Max(levels[Cleric], levels[Knight]);
                    break;
                case 1:
                    result = levels[Ranger] > 7 ? (byte)(levels[Ranger] - 7) : (byte)0;
                    break;
                case 3:
                    var priest = (byte)levels[Mage];
                    var ranger = (byte)levels[Ranger];
                    if (levels[Mage] > 0 && character.Identity.RobeOrder > 0)
                    {
                        if (moonPhase == 0)
                        {
                            priest = unchecked((byte)(priest - 1));
                        }
                        else if (moonPhase == 2 && levels[Mage] > 5)
                        {
                            priest++;
                        }
                    }

                    result = Math.Max(priest, ranger);
                    break;
                case 4:
                    result = 12;
                    break;
            }
        }

        if (spell == FireballSpell && HasEffect(character, StoredFireball) is not null)
        {
            result = 15;
        }

        if (usingItem && row is not { CastClass: 4 })
        {
            result = 6;
        }

        return result;
    }

    /// <summary>
    /// charhlp.pas:CanLevelUp (304-): whether some class below level 18 has the experience for its next level (more than 0) and is not
    /// at the race's level cap.
    /// </summary>
    // SOURCE DEFECT (C# requirement): the race table is array[0..6]; a monster race (7) reads past it and counts as capped here.
    public static bool CanLevelUp(DeathKnightsCharacter character)
    {
        var levels = character.Progression.ClassLevels;
        var race = (int)character.Identity.Race;
        for (var classId = 0; classId <= 7; classId++)
        {
            int level = levels[classId];
            if (level is < 1 or >= 18)
            {
                continue;
            }

            var required = ClassTables.ClassProgression[ClassCalculator.ClassSuborderIndex(character, (byte)classId)].Experience[level - 1];
            var capped = race is < 0 or > 6 || ClassTables.RacialLevelCaps[race][classId] <= level;
            if (character.Progression.Experience >= required && required > 0 && !capped)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// charhlp.pas:RemoveSpell (111-): the first memorized copy of the spell (one not already used up) is marked used, as bit 7 does
    /// until a rest memorizes it again. Nothing without a spell block.
    /// </summary>
    public static DeathKnightsCharacter RemoveSpell(DeathKnightsCharacter character, byte spell)
    {
        if (character.Spells is not { } block)
        {
            return character;
        }

        var memorized = block.Memorized.ToList();
        var first = memorized.Where(entry => entry.Spell == spell && !entry.Pending).OrderBy(entry => entry.Slot).FirstOrDefault();
        var index = first is null ? -1 : memorized.IndexOf(first);
        if (index < 0)
        {
            return character;
        }

        memorized[index] = memorized[index] with { Pending = true };
        return character with { Spells = block with { Memorized = memorized } };
    }

    /// <summary>charhlp.pas:AddItemCopy (122-): a copy of the item at the end of the creature's items.</summary>
    public static DeathKnightsCharacter AddItemCopy(DeathKnightsCharacter character, Item item) =>
        character with { Items = [.. character.Items, item with { }] };
}
