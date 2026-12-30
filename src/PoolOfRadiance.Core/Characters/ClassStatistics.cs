using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace PoolOfRadiance.Core.Characters;

/// <summary>The statistics that follow from a character's class levels (OVL23.PAS, the class statistics unit).</summary>
public static class ClassStatistics
{
    private const int ClericSpells = 0;
    private const int MagicUserSpells = 1;
    private const int FighterExtraAttackLevel = 6;
    private const int DexteritySkills = 5;

    /// <summary>
    /// OVL23.PAS:42-83, RecalcClassStats: to hit, highest level, the fighter's attacks, the slots of clerics and
    /// magic-users above level 1, the cleric's spells, saving throws and thief skills. The game runs it when a character
    /// joins the party (OVL17.PAS:575), trains or is restored.
    /// </summary>
    public static void Recalculate(PoolCharacter character)
    {
        character.ToHit = 0;
        for (var index = 0; index < PoolCharacter.ClassCount; index++)
        {
            var level = character.ClassLevels[index];
            character.ToHit = Math.Max(character.ToHit, ClassTables.ToHit[index][level]);
            character.HighestLevel = Math.Max(character.HighestLevel, level);
            switch ((CharacterClass)index)
            {
                case CharacterClass.Fighter:
                    character.Attacks = (byte)(level > FighterExtraAttackLevel ? 3 : 2);
                    break;
                // DECIDED (user, 2026-12-27): the extra attack of DKK's paladins and rangers; the source gives none.
                case CharacterClass.Paladin when level > PaladinRangerRules.PaladinExtraAttackAbove:
                case CharacterClass.Ranger when level > PaladinRangerRules.RangerExtraAttackAbove:
                    character.Attacks = 3;
                    break;
                case CharacterClass.Cleric when level > 1:
                    ClassTables.ClericSlots[level].ToArray().CopyTo(character.SpellSlots[ClericSpells], 0);
                    AddWisdomBonusSpells(character);
                    for (var spell = 1; spell <= PoolCharacter.SpellCount; spell++)
                    {
                        var (spellClass, spellLevel) = ClassTables.Spells[spell];
                        // SOURCE DEFECT: OVL23.PAS:71-74 also tests the last spell, of level 7, whose slot lies past
                        // SpellSlots, on the monster experience value (0 for a party member). C# has no such byte, so
                        // HasSlot answers no.
                        if (spellClass == ClericSpells && HasSlot(character, ClericSpells, spellLevel))
                        {
                            character.KnownSpells[spell] = true;
                        }
                    }
                    break;
                case CharacterClass.MagicUser when level > 1:
                    ClassTables.MagicUserSlots[level].ToArray().CopyTo(character.SpellSlots[MagicUserSpells], 0);
                    break;
            }
        }
        ComputeSavingThrows(character);
        if (character.Level(CharacterClass.Thief) > 0)
        {
            ComputeThiefSkills(character);
        }
    }

    private static bool HasSlot(PoolCharacter character, int spellClass, int spellLevel) =>
        spellLevel >= 1 && spellLevel <= PoolCharacter.SpellLevels && character.SpellSlots[spellClass][spellLevel - 1] > 0;

    /// <summary>OVL23.PAS:89-99, AddWisdomBonusSpells: only a level that already has a slot gains.</summary>
    public static void AddWisdomBonusSpells(PoolCharacter character)
    {
        var slots = character.SpellSlots[ClericSpells];
        foreach (var level in WisdomSpellBonus.SpellLevels(character.Score(Ability.Wisdom)))
        {
            if (level <= PoolCharacter.SpellLevels && slots[level - 1] > 0)
            {
                slots[level - 1]++;
            }
        }
    }

    /// <summary>OVL23.PAS:104-118, ComputeSavingThrows: the best (lowest) of the classes, 20 with none.</summary>
    public static void ComputeSavingThrows(PoolCharacter character)
    {
        var rows = Enumerable.Range(0, PoolCharacter.ClassCount)
            .Where(index => character.ClassLevels[index] > 0)
            .Select(index => ClassTables.SavingThrows[index][character.ClassLevels[index]]);
        ClassSaves.Best(PoolCharacter.SavingThrowCount, rows).CopyTo(character.SavingThrows, 0);
    }

    /// <summary>
    /// OVL23.PAS:124-139, ComputeThiefSkills: the thief level's value plus the race's and, for the first five, the
    /// dexterity's adjustment. A race penalty larger than the value gives 0, and so does a total below 0
    /// (<see cref="ThiefSkillRules.Stored"/>).
    /// </summary>
    public static void ComputeThiefSkills(PoolCharacter character)
    {
        var level = character.Level(CharacterClass.Thief);
        for (var skill = 0; skill < PoolCharacter.ThiefSkillCount; skill++)
        {
            var value = ClassTables.ThiefByLevel[level][skill];
            var race = ClassTables.ThiefByRace[(int)character.Race][skill];
            if (race < 0 && -race > value)
            {
                character.ThiefSkills[skill] = 0;
                continue;
            }
            var total = value + race;
            if (skill < DexteritySkills)
            {
                total += ClassTables.ThiefByDexterity[character.Score(Ability.Dexterity)][skill];
            }
            character.ThiefSkills[skill] = ThiefSkillRules.Stored(total);
        }
    }
}
