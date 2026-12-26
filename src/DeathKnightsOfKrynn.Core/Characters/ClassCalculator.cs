using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Knights;
using Krynn.Core.Deities;
using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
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
    public static void AdjustLevelHitPoints(
        DeathKnightsCharacter character, byte classMask, byte divisor, bool gaining, Func<byte, byte, byte> roll)
    {
        unchecked
        {
            var hit = character.HitPoints;
            if (divisor > 0)
            {
                var (rolled, bonus) = LevelHitPoints.Roll(
                    character.Progression.ClassLevels,
                    classMask,
                    divisor,
                    DeityRules.FollowsGoodGod(character.Identity.Deity),
                    index => ClassConHpBonus(character, (byte)index),
                    (dice, sides) => roll(dice, sides));
                var total = (byte)rolled;
                var missing = (byte)(hit.Maximum - hit.Current);
                if (gaining)
                {
                    hit = hit.With(_w => {
                        _w.BaseMaximum = (byte)(hit.BaseMaximum + total);
                        _w.Maximum = (byte)(hit.Maximum + total + bonus);
                     });
                }
                else
                {
                    // SOURCE DEFECT: viewchar.pas:1281-1401 keep the amount lost in a Byte, so a Constitution penalty larger than the
                    // hit points rolled wraps to about 254 and leaves the character with none; kept as it is.
                    var amount = (byte)(total + bonus);
                    var cap = HitPointCap(character);
                    if (hit.Maximum - amount > cap)
                    {
                        amount = (byte)(hit.Maximum - cap);
                    }

                    hit = hit.With(_w => {
                        _w.BaseMaximum = hit.BaseMaximum > total ? (byte)(hit.BaseMaximum - total) : (byte)0;
                        _w.Maximum = amount > hit.Maximum ? (byte)0 : (byte)(hit.Maximum - amount);
                     });
                }

                hit = hit.With(_w => { _w.Current = missing > hit.Maximum ? (byte)0 : (byte)(hit.Maximum - missing); });
            }
            else
            {
                hit = hit.With(_w => { _w.Current = 0; _w.BaseMaximum = 0; _w.Maximum = 0; });
            }

            character.HitPoints = hit;
        }
    }

    /// <summary>
    /// classcal.pas:RecalcClassStats: THAC0 and attack rate from the class levels, the spell slots, the saves, the thief skills, the
    /// class mask, the highest level, and the readied items the classes may not use put away (unless cursed).
    /// </summary>
    // PORT DEFECT: classcal.pas:167-171 put away the items in the character's equipped[] slots; the port derives them from the
    // items (EquippedSlots.Of, as CharacterStats does), and with no item table (null) puts none away.
    public static void RecalcClassStats(DeathKnightsCharacter character, BaseItemTable? table)
    {
        var levels = character.Progression.ClassLevels;
        var stats = ClassRecalculation.Calculate(levels, character.Identity.Deity, character.Identity.Race);
        var thac0 = stats.Thac0;
        var attackRate = stats.AttackRate ?? character.Combat.AttackRate;

        character.Spells = RecalcSpellSlots(character);
        character.Combat.BaseThac0 = thac0;
        character.Combat.AttackRate = attackRate;
        character.Combat.SavingThrows = RecalcSaves(character);
        if (levels[Thief] > 0)
        {
            character.Combat.ThiefSkills = RecalcThiefSkills(character);
        }

        var classMask = stats.ClassMask;
        if (table is not null)
        {
            var slots = EquippedSlots.Of(character, table);
            var away = new HashSet<Item>(ReferenceEqualityComparer.Instance);
            for (var slot = 0; slot < EquippedSlots.Count; slot++)
            {
                if (slots[slot] is { } item && (table[item.Type].ClassMask & classMask) == 0 && !item.Cursed)
                {
                    away.Add(item);
                }
            }

            foreach (var item in away)
            {
                item.Equipped = false;
            }
        }

        character.Combat.ClassMask = classMask;
        character.Progression.HighestLevel = stats.HighestLevel;
    }

    /// <summary>classcal.pas:RecalcSaves: each of the five saves is the best of the classes' tables, plus Constitution's bonus to save 0.</summary>
    public static IReadOnlyList<byte> RecalcSaves(DeathKnightsCharacter character)
    {
        var found = character.Items.Any(item => item.Special > 0x80 && item.Equipped && (item.Special & 0x7F) == 6);
        return ClassSavingThrows.Calculate(
            ClassTables.SavingThrows,
            character.Progression.ClassLevels,
            character.Identity.Race,
            character.Abilities[ConstitutionIndex].Current,
            found);
    }

    /// <summary>classcal.pas:RecalcThiefSkills: the base for the thief level plus the race adjustment, and for skills 1 to 5 Dexterity's.</summary>
    public static IReadOnlyList<byte> RecalcThiefSkills(DeathKnightsCharacter character)
    {
        var level = character.Progression.ClassLevels[Thief];
        var dexterity = character.Abilities[DexterityIndex].Current;
        var skills = character.Combat.ThiefSkills.ToArray();
        for (var skill = 0; skill < 8; skill++)
        {
            skills[skill] = ClassRecalculation.StoredThiefSkill(
                ClassRecalculation.ThiefSkill(level, skill, character.Identity.Race, dexterity));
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

        var (slots, learnsClericSpells) = ClassRecalculation.SpellSlots(
            character.Progression.ClassLevels, character.Identity.Deity, character.Identity.KnightOrder,
            character.Identity.RobeOrder, character.Abilities[WisdomIndex].Current);
        var known = block.Known.ToArray();
        if (learnsClericSpells)
        {
            LearnFirstList(slots, known, 7);
        }

        // classcal.pas:96-108: a ranger above level 7 knows the druid spells of the levels it has slots in.
        if (character.Progression.ClassLevels[Ranger] > 7)
        {
            for (var spell = 1; spell <= SpellTable.Count; spell++)
            {
                var row = SpellTable.Get((byte)spell)!.Value;
                if (row.CastClass == 1 && row.Level is >= 1 and <= 8 && slots[1, row.Level] > 0)
                {
                    known[spell - 1] = 1;
                }
            }
        }

        var rows = new List<IReadOnlyList<byte>>();
        for (var castClass = 0; castClass < 4; castClass++)
        {
            rows.Add([.. Enumerable.Range(1, 8).Select(level => slots[castClass, level])]);
        }

        return block.With(_w => { _w.Slots = rows; _w.Known = known; });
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
