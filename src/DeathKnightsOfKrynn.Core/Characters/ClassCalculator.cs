using Krynn.Core.Characters;
using Krynn.Core.Knights;
using Krynn.Core.Deities;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>
/// classcal.pas (DKK): RecalcClassStats (132-178), RecalcSpellSlots (21-130), RecalcClericSlots (180-202), RecalcSaves (204-244)
/// and RecalcThiefSkills; charhlp.pas: ClassSuborderIndex (1758-1780), ClassConAdj; viewchar.pas: ClassConHpBonus, HitPointCap
/// and AdjustLevelHitPoints. Each works on a copy of the character and returns it.
/// </summary>
// SOURCE DEFECT (C# requirement): the tables are indexed without range checks in the Pascal: a class level of 0 for the THAC0
// row is in range, but a level of 1 for classProgression.experience (which starts at 2), a Dexterity outside 9..19 or a race
// outside 0..6 for the thief adjustments read the memory next to the table. Each is read as 0 here.
public static class ClassCalculator
{
    private const int WisdomIndex = (int)AbilityIndex.Wisdom;
    private const int DexterityIndex = (int)AbilityIndex.Dexterity;
    private const int ConstitutionIndex = (int)AbilityIndex.Constitution;
    private const byte Fighter = 2;
    private const byte Paladin = 3;
    private const byte Ranger = 4;
    private const byte Mage = 5;
    private const byte Thief = 6;
    private const byte Knight = 7;

    /// <summary>charhlp.pas:ClassSuborderIndex: the row of GDConsts.classProgression a class uses for this character.</summary>
    // SOURCE DEFECT (C# requirement): charhlp.pas:1763-1768 leave the index unset for a knight order outside 1..3; it is 0 here.
    public static byte ClassSuborderIndex(DeathKnightsCharacter character, byte classId) => classId switch
    {
        0 => DeityRules.ProgressionIndex(character.Identity.Deity),
        Knight => KnightRules.SubOrderIndex(character.Identity.KnightOrder) ?? 0,
        Fighter => 2,
        Ranger => 6,
        Mage => RobeRules.MageProgressionRow(character.Identity.RobeOrder),
        Thief => 9,
        Paladin => 10,
        _ => 0,
    };

    /// <summary>charhlp.pas:ClassConAdj: the Constitution adjustment to hit points; more for the fighting classes.</summary>
    // SOURCE DEFECT (C# requirement): charhlp.pas:319- leaves the adjustment unset for a Constitution outside 3..19; 0 here.
    public static sbyte ClassConAdj(DeathKnightsCharacter character, byte classId)
    {
        var constitution = character.Abilities[ConstitutionIndex].Current;
        return constitution switch
        {
            3 => -2,
            >= 4 and <= 6 => -1,
            >= 7 and <= 14 => 0,
            15 => 1,
            16 => 2,
            >= 17 and <= 19 => classId is Fighter or Ranger or Paladin or Knight ? (sbyte)(constitution - 14) : (sbyte)2,
            _ => 0,
        };
    }

    /// <summary>viewchar.pas:ClassConHpBonus: GDConsts.constitutionHitPointTable, and more for the fighting classes.</summary>
    // SOURCE DEFECT (C# requirement): the table is array[3..25]; a Constitution outside it reads 0 here.
    public static sbyte ClassConHpBonus(DeathKnightsCharacter character, byte classId)
    {
        var constitution = character.Abilities[ConstitutionIndex].Current;
        var score = constitution is >= 3 and <= 25 ? ClassTables.ConstitutionHitPoints[constitution - 3] : 0;
        if (classId is Fighter or Knight or Paladin or Ranger)
        {
            score += constitution switch
            {
                17 => 1,
                18 => 2,
                19 or 20 => 3,
                >= 21 and <= 23 => 4,
                24 or 25 => 5,
                _ => 0,
            };
        }

        return (sbyte)score;
    }

    /// <summary>viewchar.pas:HitPointCap: the most hit points the classes and levels could give, averaged over the classes.</summary>
    public static byte HitPointCap(DeathKnightsCharacter character)
    {
        var levels = character.Progression.ClassLevels;
        var deity = character.Identity.Deity;
        var count = 0;
        ushort sum = 0;
        unchecked
        {
            for (var index = 0; index < 8; index++)
            {
                if (levels[index] <= 0)
                {
                    continue;
                }

                int level = levels[index];
                int modifier = ClassConAdj(character, (byte)index);
                count++;
                if ((byte)level < ClassTables.FirstFixedHpLevel[index])
                {
                    sum = (ushort)(sum + index switch
                    {
                        0 => deity <= 4 ? (modifier + 8) * (level + 1) : (modifier + 8) * level,
                        1 => (modifier + 8) * level,
                        Fighter or Paladin => (modifier + 10) * level,
                        Knight => (modifier + 10) * (level + 1),
                        Ranger => (modifier + 8) * (level + 1),
                        Mage => (modifier + 4) * level,
                        Thief => (modifier + 6) * level,
                        _ => 0,
                    });
                }
                else
                {
                    var excess = (byte)(level - ClassTables.FirstFixedHpLevel[index] + 1);
                    sum = (ushort)(sum + index switch
                    {
                        0 => modifier * 9 + 72 + excess * 2,
                        1 => 112,
                        Fighter or Paladin or Knight => modifier * 9 + 90 + excess * 3,
                        Ranger => modifier * 11 + 88 + excess * 2,
                        Mage => modifier * 11 + 44 + excess,
                        Thief => modifier * 10 + 60 + excess * 2,
                        _ => 0,
                    });
                }
            }

            return count > 0 ? (byte)(sum / count) : (byte)0;
        }
    }

    /// <summary>
    /// viewchar.pas:AdjustLevelHitPoints (88-): the hit points a level gained or lost is worth for the classes in
    /// <paramref name="classMask"/>, shared among <paramref name="divisor"/> classes: the better of two rolls plus Constitution
    /// below the fixed-gain level, a fixed 1 to 3 at or above it (which replaces the running total, as the source does); losing is
    /// limited by HitPointCap. A divisor of 0 zeroes the hit points.
    /// </summary>
    public static DeathKnightsCharacter AdjustLevelHitPoints(
        DeathKnightsCharacter character, byte classMask, byte divisor, bool gaining, Func<byte, byte, byte> roll)
    {
        unchecked
        {
            byte total = 0;
            byte secondary = 0;
            var levels = character.Progression.ClassLevels;
            for (var index = 0; index < 8; index++)
            {
                if (levels[index] <= 0 || (ClassTables.TrainingClassBits[index] & classMask) == 0)
                {
                    continue;
                }

                if ((byte)levels[index] < ClassTables.FirstFixedHpLevel[index])
                {
                    byte dice;
                    if (levels[index] > 1 || (index == 0 && !DeityRules.FollowsGoodGod(character.Identity.Deity)))
                    {
                        dice = 1;
                    }
                    else
                    {
                        dice = ClassTables.FirstLevelHitDice[index];
                    }

                    var first = roll(dice, ClassTables.HitDieSides[index]);
                    var second = roll(dice, ClassTables.HitDieSides[index]);
                    total += second > first ? second : first;
                    secondary += (byte)(dice * ClassConHpBonus(character, (byte)index));
                }
                else
                {
                    total = index switch
                    {
                        Fighter or Paladin or Knight => 3,
                        Ranger or 0 or Thief => 2,
                        Mage => 1,
                        _ => total,
                    };
                }
            }

            var hit = character.HitPoints;
            if (divisor > 0)
            {
                total = (byte)(total / divisor);
                if (total < 1)
                {
                    total = 1;
                }

                secondary = (byte)(secondary / divisor);
                var missing = (byte)(hit.Maximum - hit.Current);
                if (gaining)
                {
                    hit = hit with
                    {
                        BaseMaximum = (byte)(hit.BaseMaximum + total),
                        Maximum = (byte)(hit.Maximum + total + secondary),
                    };
                }
                else
                {
                    var amount = (byte)(total + secondary);
                    var cap = HitPointCap(character);
                    if (hit.Maximum - amount > cap)
                    {
                        amount = (byte)(hit.Maximum - cap);
                    }

                    hit = hit with
                    {
                        BaseMaximum = hit.BaseMaximum > total ? (byte)(hit.BaseMaximum - total) : (byte)0,
                        Maximum = amount > hit.Maximum ? (byte)0 : (byte)(hit.Maximum - amount),
                    };
                }

                hit = hit with { Current = missing > hit.Maximum ? (byte)0 : (byte)(hit.Maximum - missing) };
            }
            else
            {
                hit = hit with { Current = 0, BaseMaximum = 0, Maximum = 0 };
            }

            return character with { HitPoints = hit };
        }
    }

    /// <summary>
    /// classcal.pas:RecalcClassStats: THAC0 and attack rate from the class levels, the spell slots, the saves, the thief skills, the
    /// class mask, the highest level, and the readied items the classes may not use put away (unless cursed).
    /// </summary>
    // PORT DEFECT: classcal.pas:167-171 put away the items in the character's equipped[] slots; the port derives them from the
    // items (EquippedSlots.Of, as CharacterStats does), and with no item table (null) puts none away.
    public static DeathKnightsCharacter RecalcClassStats(DeathKnightsCharacter character, BaseItemTable? table)
    {
        var levels = character.Progression.ClassLevels;
        byte thac0 = 0;
        var attackRate = character.Combat.AttackRate;
        for (var index = 0; index < 8; index++)
        {
            var level = levels[index];
            var row = level is >= 0 and <= 18 ? ClassTables.Thac0[index][level] : (byte)0;
            if (row > thac0)
            {
                thac0 = row;
            }

            if (index is Fighter or Knight or Paladin && level > 6)
            {
                attackRate = level > 12 ? (byte)4 : (byte)3;
            }
            else if (index == Ranger && level > 7)
            {
                attackRate = 3;
            }
        }

        var race = character.Identity.Race;
        var deity = character.Identity.Deity;
        if (DeityRules.Thac0Bonus(deity, race is Race.MountainDwarf or Race.HillDwarf) > 0)
        {
            thac0++;
        }

        var result = character with
        {
            Spells = RecalcSpellSlots(character),
            Combat = character.Combat with { BaseThac0 = thac0, AttackRate = attackRate },
        };
        result = result with { Combat = result.Combat with { SavingThrows = RecalcSaves(result) } };
        if (levels[Thief] > 0)
        {
            result = result with { Combat = result.Combat with { ThiefSkills = RecalcThiefSkills(result) } };
        }

        byte classMask = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] > 0)
            {
                classMask = unchecked((byte)(classMask + ClassTables.ClassMaskBits[index]));
            }
        }

        var items = result.Items;
        if (table is not null)
        {
            var slots = EquippedSlots.Of(result, table);
            var away = new HashSet<Item>(ReferenceEqualityComparer.Instance);
            for (var slot = 0; slot < EquippedSlots.Count; slot++)
            {
                if (slots[slot] is { } item && (table[item.Type].ClassMask & classMask) == 0 && !item.Cursed)
                {
                    away.Add(item);
                }
            }

            items = [.. items.Select(item => away.Contains(item) ? item with { Equipped = false } : item)];
        }

        sbyte highest = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] > highest)
            {
                highest = levels[index];
            }
        }

        return result with
        {
            Items = items,
            Combat = result.Combat with { ClassMask = classMask },
            Progression = result.Progression with { HighestLevel = highest },
        };
    }

    /// <summary>classcal.pas:RecalcSaves: each of the five saves is the best of the classes' tables, plus Constitution's bonus to save 0.</summary>
    public static IReadOnlyList<byte> RecalcSaves(DeathKnightsCharacter character)
    {
        var found = character.Items.Any(item => item.Special > 0x80 && item.Equipped && (item.Special & 0x7F) == 6);
        var levels = character.Progression.ClassLevels;
        var race = character.Identity.Race;
        var constitution = character.Abilities[ConstitutionIndex].Current;
        var saves = new byte[5];
        for (var index = 0; index < 5; index++)
        {
            saves[index] = 20;
            for (var cls = 0; cls < 8; cls++)
            {
                if (levels[cls] is > 0 and <= 18 && saves[index] > ClassTables.SavingThrows[cls][levels[cls] - 1][index])
                {
                    saves[index] = ClassTables.SavingThrows[cls][levels[cls] - 1][index];
                }
            }

            if (index == 0)
            {
                if (race is Race.MountainDwarf or Race.Kender or Race.HillDwarf || found)
                {
                    saves[0] += (byte)(constitution switch
                    {
                        >= 4 and <= 6 => 1,
                        >= 7 and <= 10 => 2,
                        >= 11 and <= 13 => 3,
                        >= 14 and <= 17 => 4,
                        18 => 5,
                        _ => 0,
                    });
                }

                saves[0] += (byte)(constitution switch
                {
                    19 or 20 => 1,
                    21 or 22 => 2,
                    23 or 24 => 3,
                    25 => 4,
                    _ => 0,
                });
            }
        }

        return saves;
    }

    /// <summary>classcal.pas:RecalcThiefSkills: the base for the thief level plus the race adjustment, and for skills 1 to 5 Dexterity's.</summary>
    public static IReadOnlyList<byte> RecalcThiefSkills(DeathKnightsCharacter character)
    {
        var level = character.Progression.ClassLevels[Thief];
        var race = (int)character.Identity.Race;
        var dexterity = character.Abilities[DexterityIndex].Current;
        var skills = character.Combat.ThiefSkills.ToArray();
        for (var skill = 1; skill <= 8; skill++)
        {
            var value = (level is >= 1 and <= 18 ? ClassTables.ThiefSkillBase[level - 1][skill - 1] : 0)
                + (race is >= 0 and <= 6 ? ClassTables.ThiefSkillRaceAdjust[race][skill - 1] : 0);
            if (skill < 6 && dexterity is >= 9 and <= 19)
            {
                value += ClassTables.ThiefSkillDexterityAdjust[dexterity - 9][skill - 1];
            }

            skills[skill - 1] = unchecked((byte)value);
        }

        return skills;
    }

    /// <summary>classcal.pas:RecalcSpellSlots: the slots and the spells known follow from the class levels; nothing without a spell block.</summary>
    public static SpellBlock? RecalcSpellSlots(DeathKnightsCharacter character)
    {
        if (character.Spells is not { } block)
        {
            return null;
        }

        var slots = new byte[4, 9];
        var known = block.Known.ToArray();
        var levels = character.Progression.ClassLevels;
        unchecked
        {
            for (var index = 0; index < 8; index++)
            {
                int level = levels[index];
                if (level <= 0)
                {
                    continue;
                }

                switch (index)
                {
                    case 0:
                        var cleric = (int)DeityRules.ProgressionIndex(character.Identity.Deity);
                        slots[0, 1]++;
                        AddSlots(slots, 0, cleric, 2, level, 1, 7);
                        ClericSlots(character, slots);
                        LearnFirstList(slots, known, 7);
                        break;
                    case Paladin when level > 8:
                        AddSlots(slots, 0, 10, 9, level, 1, 4);
                        LearnFirstList(slots, known, 4);
                        break;
                    case Knight when level > 5 && KnightRules.SpellProgressionRow(character.Identity.KnightOrder) is { } knightRow:
                        AddSlots(slots, 0, knightRow, 6, level, 1, 7);
                        LearnFirstList(slots, known, 7);
                        break;
                    case Ranger when level > 7:
                        for (var k = 8; k <= level; k++)
                        {
                            for (var j = 1; j <= 4; j++)
                            {
                                slots[1, j] += ClassTables.ClassProgression[6].SpellSlots[k - 2][j - 1];
                            }

                            for (var j = 5; j <= 8; j++)
                            {
                                slots[3, j - 4] += ClassTables.ClassProgression[6].SpellSlots[k - 2][j - 1];
                            }
                        }

                        for (var spell = 1; spell <= SpellTable.Count; spell++)
                        {
                            var row = SpellTable.Get((byte)spell)!.Value;
                            if (row.CastClass == 1 && row.Level is >= 1 and <= 8 && slots[1, row.Level] > 0)
                            {
                                known[spell - 1] = 1;
                            }
                        }

                        break;
                    case Mage:
                        slots[3, 1]++;
                        AddSlots(slots, 3, RobeRules.MageProgressionRow(character.Identity.RobeOrder), 2, level, 1, 8);
                        break;
                }
            }
        }

        var rows = new List<IReadOnlyList<byte>>();
        for (var castClass = 0; castClass < 4; castClass++)
        {
            rows.Add([.. Enumerable.Range(1, 8).Select(level => slots[castClass, level])]);
        }

        return block with { Slots = rows, Known = known };
    }

    private static void AddSlots(byte[,] slots, int row, int progression, int firstLevel, int level, int firstSlot, int lastSlot)
    {
        for (var k = firstLevel; k <= level; k++)
        {
            for (var j = firstSlot; j <= lastSlot; j++)
            {
                slots[row, j] += ClassTables.ClassProgression[progression].SpellSlots[k - 2][j - 1];
            }
        }
    }

    // classcal.pas:RecalcClericSlots (180-202): the cleric row again, with Wisdom's extra slots.
    private static void ClericSlots(DeathKnightsCharacter character, byte[,] slots)
    {
        var level = character.Progression.ClassLevels[0];
        if (level <= 0)
        {
            return;
        }

        var progression = (int)DeityRules.ProgressionIndex(character.Identity.Deity);
        for (var j = 2; j <= 7; j++)
        {
            slots[0, j] = 0;
        }

        slots[0, 1] = (byte)(progression == 0 ? 1 : 2);
        AddSlots(slots, 0, progression, 2, level, 1, 7);
        var wisdom = character.Abilities[WisdomIndex].Current;
        if (wisdom > 12 && slots[0, 1] > 0) { slots[0, 1]++; }
        if (wisdom > 13 && slots[0, 1] > 0) { slots[0, 1]++; }
        if (wisdom > 14 && slots[0, 2] > 0) { slots[0, 2]++; }
        if (wisdom > 15 && slots[0, 2] > 0) { slots[0, 2]++; }
        if (wisdom > 16 && slots[0, 3] > 0) { slots[0, 3]++; }
        if (wisdom > 17 && slots[0, 4] > 0) { slots[0, 4]++; }
    }

    // The spells of GDConsts.spellsByLevel's first list for each slot level the cleric row has a slot in (up to ten, ending at a 0).
    private static void LearnFirstList(byte[,] slots, byte[] known, int lastLevel)
    {
        for (var k = 1; k <= lastLevel; k++)
        {
            if (slots[0, k] == 0)
            {
                continue;
            }

            var list = ClassTables.SpellsByLevel[0][k - 1];
            foreach (var spell in list)
            {
                if (spell == 0)
                {
                    break;
                }

                known[spell - 1] = 1;
            }
        }
    }
}
