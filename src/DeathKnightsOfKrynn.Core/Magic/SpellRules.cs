using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>magic.pas (DKK): the spell lookups with no screen: SpellKnown, ClassCanCastSpell, CalcSpellRange, CalcSpellDuration and the choice of spells in GenerateSpellList.</summary>
public static class SpellRules
{
    private const int Cleric = 0, Paladin = 3, Ranger = 4, Mage = 5, Knight = 7;
    private const byte BodySlot = 2;
    private const byte SlowPoison = 26;

    /// <summary>The lists GenerateSpellList builds (its mode).</summary>
    public enum ListMode : byte { Memorized = 0, Known = 1, CurrentScroll = 2, AllScrolls = 3, Learnable = 4, Pending = 5, MarkedScrolls = 6 }

    /// <summary>
    /// magic.pas:SpellKnown (403-): whether a deity gift (cast class 2) is among the memorized spells. Bit 7 of the id is ignored.
    /// </summary>
    // SOURCE DEFECT: magic.pas:407-419 search memorized slots 1..73, so the first slot (0) is never searched.
    public static bool SpellKnown(DeathKnightsCharacter character, byte spell)
    {
        spell &= 0x7F;
        if (character.Spells is null || SpellTable.Get(spell) is not { CastClass: 2 })
        {
            return false;
        }

        return character.Spells.Memorized.Any(slot => slot.Slot >= 1 && slot.Spell == spell);
    }

    /// <summary>
    /// magic.pas:ClassCanCastSpell (412-): whether the character's classes and stats let it cast the spell, by its cast class.
    /// </summary>
    /// <param name="inCombat">GDVars.interfaceState = IN_COMBAT.</param>
    /// <param name="table">Tells whether an equipped item is body armor (slot 2).</param>
    // SOURCE DEFECT (C# requirement): a spell id outside the table (0 or past 114) reads outside spellTable in magic.pas:416; it cannot cast here.
    public static bool ClassCanCastSpell(DeathKnightsCharacter character, byte spell, bool inCombat, BaseItemTable table)
    {
        spell &= 0x7F;
        if (SpellTable.Get(spell) is not { } info)
        {
            return false;
        }

        var levels = character.Progression.ClassLevels;
        var wisdom = character.Abilities[2].Current;
        var intelligence = character.Abilities[1].Current;
        switch (info.CastClass)
        {
            case 0 or 2:
                return wisdom > 8 && (levels[Cleric] > 0 || levels[Knight] > 5 || levels[Paladin] > 8);
            case 1:
                return wisdom > 8 && levels[Ranger] > 7;
            case 3:
                var armored = character.Items.Any(item => item.Equipped && table[item.Type].Slot == BodySlot);
                return intelligence > 8
                    && !(character.Identity.Race == Race.Human && armored && levels[Ranger] <= 8 && inCombat)
                    && (levels[Ranger] > 8 || levels[Mage] > 0);
            default:
                return false;
        }
    }

    /// <summary>
    /// magic.pas:CalcSpellRange (871-): base plus per-level range times the caster level (an item casts at level 6); a spell with a
    /// targeting gets at least 1 and 255 becomes 1.
    /// </summary>
    // SOURCE DEFECT (C# requirement): a spell outside the table reads outside spellTable (magic.pas:874); it has range 0 here.
    public static byte CalcSpellRange(byte spell, byte casterLevel, bool usingItem)
    {
        if (SpellTable.Get(spell) is not { } info)
        {
            return 0;
        }

        unchecked
        {
            var resolved = usingItem
                ? (byte)(info.RangePerLevel * 6 + info.Range)
                : (byte)(info.Range + info.RangePerLevel * casterLevel);
            if (resolved == 0 && info.Targeting != 0)
            {
                resolved = 1;
            }

            return resolved == 255 ? (byte)1 : resolved;
        }
    }

    /// <summary>
    /// magic.pas:CalcSpellDuration (888-): fixed 3780 for Slow Poison, 5d4 for spells 57 and 61, 1d4 times 10 plus 40 for 59, otherwise the
    /// table's duration plus its duration per level times the caster level.
    /// </summary>
    /// <param name="roll">fxengine.pas:RollDice(count, sides).</param>
    public static ushort CalcSpellDuration(byte spell, byte casterLevel, Func<byte, byte, byte> roll)
    {
        unchecked
        {
            switch (spell)
            {
                case SlowPoison:
                    return 3780;
                case 57 or 61:
                    return roll(5, 4);
                case 59:
                    return (ushort)(roll(1, 4) * 10 + 40);
            }

            // SOURCE DEFECT (C# requirement): a spell outside the table reads outside spellTable (magic.pas:898); it lasts 0 here.
            return SpellTable.Get(spell) is { } info ? (ushort)(info.DurationPerLevel * casterLevel + info.Duration) : (ushort)0;
        }
    }

    /// <summary>
    /// magic.pas:GenerateSpellList (775-), the choice of entries for modes 0, 1, 4 and 5, in the order the source offers them to
    /// InsertSpellEntry (which sorts them by level). Memorized lists carry bit 7 of the slot for a pending one.
    /// </summary>
    // The scroll modes (2, 3 and 6) are in GenerateSpellList.
    public static IReadOnlyList<byte> SelectSpells(
        DeathKnightsCharacter character, ListMode mode, bool inCombat, BaseItemTable table)
    {
        var spells = character.Spells;
        var result = new List<byte>();
        if (spells is null)
        {
            return result;
        }

        switch (mode)
        {
            case ListMode.Memorized:
                result.AddRange(spells.Memorized.Where(slot => !slot.Pending && ClassCanCastSpell(character, slot.Spell, inCombat, table))
                    .Select(slot => slot.Spell));
                break;
            case ListMode.Pending:
                result.AddRange(spells.Memorized.Where(slot => slot.Pending && ClassCanCastSpell(character, slot.Spell, inCombat, table))
                    .Select(slot => (byte)(slot.Spell | 0x80)));
                break;
            case ListMode.Known:
                for (var spell = 1; spell <= SpellTable.Count; spell++)
                {
                    if (spells.Known[spell - 1] != 0 && ClassCanCastSpell(character, (byte)spell, inCombat, table)
                        && !SpellKnown(character, (byte)spell))
                    {
                        result.Add((byte)spell);
                    }
                }

                break;
            case ListMode.Learnable:
                var row = character.Identity.RobeOrder == 1 ? 1 : 2;
                for (var kind = 1; kind <= 8; kind++)
                {
                    if (spells.Slots[3][kind - 1] == 0)
                    {
                        continue;
                    }

                    foreach (var spell in ClassTables.SpellsByLevel[row][kind - 1].TakeWhile(spell => spell != 0))
                    {
                        if (spells.Known[spell - 1] == 0)
                        {
                            result.Add(spell);
                        }
                    }
                }

                break;
        }

        return result;
    }

    /// <summary>
    /// magic.pas:GenerateSpellList (775-): the whole list, rows and level headings. Modes 0, 1, 4 and 5 insert their spells sorted by
    /// level (<see cref="SelectSpells"/>) and group them under headings; 2, 3 and 6 are the scroll lists, in scroll order with no
    /// grouping step (their lines bring their own headings).
    /// </summary>
    /// <param name="currentScroll">The place in the character's items of the scroll mode 2 reads (GDVars.scroll).</param>
    /// <returns>The list, or null when it is empty; and the character, whose scrolls may have become identified.</returns>
    // SOURCE DEFECT (C# requirement): mode 2 reads GDVars.scroll (magic.pas:736-), which is nil when no scroll is chosen; with no scroll the
    // list is empty here.
    public static (SpellList? List, DeathKnightsCharacter Character) GenerateSpellList(
        DeathKnightsCharacter character, ListMode mode, bool inCombat, BaseItemTable table, int? currentScroll = null)
    {
        var list = new SpellList();
        if (character.Spells is null && mode is not (ListMode.CurrentScroll or ListMode.AllScrolls))
        {
            return (null, character);
        }

        switch (mode)
        {
            case ListMode.CurrentScroll:
                if (currentScroll is { } scroll && scroll >= 0 && scroll < character.Items.Count)
                {
                    character = ScrollRules.AddScrollSpells(character, scroll, false, table, list);
                }

                break;
            case ListMode.AllScrolls:
                character = ScrollRules.AddAllScrollSpells(character, false, table, list);
                break;
            case ListMode.MarkedScrolls:
                character = ScrollRules.AddAllScrollSpells(character, true, table, list);
                break;
            default:
                foreach (var spell in SelectSpells(character, mode, inCombat, table))
                {
                    list.Insert(spell);
                }

                list.AddHeadings();
                break;
        }

        return (list.Rows.Count == 0 ? null : list, character);
    }
}
