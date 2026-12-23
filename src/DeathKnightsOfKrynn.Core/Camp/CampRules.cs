using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Deities;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>camp.pas: what a character is doing with spells (CanDoSpellActivity).</summary>
public enum SpellActivity : byte
{
    Cast = 1,
    Memorize = 2,
    Scribe = 3,
}

/// <summary>What marking a spell for scribing did (CampScribeMenu).</summary>
public enum ScribeResult
{
    AlreadyKnown,
    AlreadyScribing,
    CannotScribe,
    Marked,

    /// <summary>The character may scribe it, but no item holds the spell: nothing happens and nothing is said.</summary>
    NotOnAnItem,
}

/// <summary>The free spell slots DisplaySpellSlots draws: a row per spell type (0 cleric, 1 druid, 2 special, 3 magic-user), a column per level.</summary>
/// <param name="Any">True when the character has any slots or bonus to show.</param>
/// <param name="Available">Which spell types have a row.</param>
/// <param name="Text">Text[type][level - 1]: the free slots, or a blank where the character has none.</param>
/// <param name="BonusSlots">GDVars.bonusSpellSlots: a magic-user's moon bonus.</param>
public sealed record SlotDisplay(bool Any, bool[] Available, string[][] Text, int BonusSlots);

/// <summary>camp.pas (DKK): the rules of the camp menus: spell preparation, slots, the party order and the settings.</summary>
public static class CampRules
{
    public const string SpellPrepMessageNone = "";
    public const string AntiMagicMessage = "cannot cast spells in this are";
    public const string IncapacitatedPrefix = "is in no condition t";
    public const string CastingSuffix = "cast any spells";
    public const string MemorizingSuffix = "memorize spells";
    public const string ScribingSuffix = "scribe any scolls";
    public const string HasBeenSelected = "has been selected";
    public const string FarewellEnabled = "bids you farewell";
    public const string FarewellDisabled = "is dumped in a ditch";

    private const int Cleric = 0;
    private const int Mage = 5;

    /// <summary>camp.pas:Smaller (42-): the smaller of two counts.</summary>
    public static ushort Smaller(ushort a, ushort b) => b < a ? b : a;

    /// <summary>The memorized slots as the source's 74 bytes (bit 7: pending).</summary>
    public static byte[] MemorizedBytes(SpellBlock block)
    {
        var bytes = new byte[SpellBlock.MemorizedSlotCount];
        foreach (var spell in block.Memorized)
        {
            if (spell.Slot >= 0 && spell.Slot < bytes.Length)
            {
                bytes[spell.Slot] = (byte)(spell.Spell | (spell.Pending ? 0x80 : 0));
            }
        }

        return bytes;
    }

    /// <summary>The 74 bytes back as a block's memorized list (a zero byte is an empty slot).</summary>
    public static SpellBlock WithMemorized(SpellBlock block, byte[] bytes) => block.With(_w => {
        _w.Memorized = [.. bytes.Select((value, slot) => new MemorizedSpell(slot, (byte)(value & 0x7F), value > 0x7F)).Where((_, slot) => bytes[slot] != 0)];
     });

    private static int LevelOf(byte spell) => SpellTable.Get((byte)(spell & 0x7F))?.Level ?? 0;

    /// <summary>
    /// camp.pas:CampSpellPrepTime (54-): the time to finish memorizing the pending spells and scribing the marked scrolls: a base of 4 hours
    /// when anything is pending, 6 when any of those spells is above level 2, plus 15 minutes a spell level (a level 0 spell being memorized
    /// counts as level 1). Pending spells count only while the character is enabled. The base hours are stored in its spellPrep.
    /// </summary>
    /// <returns>The time in minutes; the character's spellPrep is set in place.</returns>
    public static ushort SpellPrepTime(DeathKnightsCharacter character)
    {
        byte maxMem = 0, maxScroll = 0, countMem = 0, countScroll = 0;
        if (character.Spells is { } block)
        {
            foreach (var spell in block.Memorized)
            {
                if (spell.Pending && character.Enabled)
                {
                    var level = (byte)LevelOf(spell.Spell);
                    if (level == 0)
                    {
                        level = 1;
                    }

                    maxMem = Math.Max(maxMem, level);
                    countMem = unchecked((byte)(countMem + level));
                }
            }
        }

        foreach (var item in character.Items)
        {
            if (!ItemRules.ItemReadable(item) || item.ScrollSpells is null)
            {
                continue;
            }

            foreach (var scroll in item.ScrollSpells.Take(3))
            {
                if (scroll.Pending)
                {
                    var level = (byte)LevelOf(scroll.Spell);
                    maxScroll = Math.Max(maxScroll, level);
                    countScroll = unchecked((byte)(countScroll + level));
                }
            }
        }

        byte baseHours = 0;
        if (countMem > 0 || countScroll > 0)
        {
            baseHours = 4;
        }

        if (maxMem > 2 || maxScroll > 2)
        {
            baseHours = 6;
        }

        character.SpellPreparation = baseHours;
        return unchecked((ushort)(baseHours * 60 + countMem * 15 + countScroll * 15));
    }

    /// <summary>camp.pas:ResetMemorize (168-): drops the pending spells and the preparation time.</summary>
    public static void ResetMemorize(DeathKnightsCharacter character)
    {
        character.Spells = character.Spells is { } block ? block.With(_w => { _w.Memorized = [.. block.Memorized.Where(m => !m.Pending)]; }) : null;
        character.SpellPreparation = 0;
    }

    /// <summary>camp.pas:ResetScribe (180-): clears the pending flag of every scroll spell on the readable items.</summary>
    public static void ResetScribe(DeathKnightsCharacter character) =>
        character.Items = [.. character.Items.Select(item => ItemRules.ItemReadable(item) && item.ScrollSpells is { } list
            ? item.With(_w => { _w.ScrollSpells = [.. list.Select(s => s.With(_w => { _w.Pending = false; }))]; })
            : item)];

    /// <summary>camp.pas:ResetPartySpellActivities (193-): clears every member's scribing marks.</summary>
    public static void ResetPartySpellActivities(IList<DeathKnightsCharacter> party)
    {
        for (var i = 0; i < party.Count; i++)
        {
            ResetScribe(party[i]);
        }
    }

    /// <summary>
    /// camp.pas:SpellSlotsRemaining (211-): the free spell slots of a level and type (0 cleric, 1 druid, 2 special, 3 magic-user), the
    /// memorized and pending spells counted against its slots. The special type counts a cleric's deity gifts: 3 for deity 4, none for deity
    /// 6, 1 otherwise, less the special spells (ids 101..107) memorized.
    /// </summary>
    /// <param name="used">The slots of that level and type already taken; 0 for the special type.</param>
    // SOURCE DEFECT (C# requirement): camp.pas:221-229 leave the special count unset for a character with no cleric levels (an
    // uninitialized Byte); it starts at 0 here. camp.pas:211-247 also leave the function result unset for a character with no spells (0).
    public static byte SpellSlotsRemaining(DeathKnightsCharacter character, int spellLevel, int spellClass, out byte used)
    {
        used = 0;
        if (character.Spells is not { } block)
        {
            return 0;
        }

        var memorized = MemorizedBytes(block);
        if (spellClass == 2)
        {
            byte count = 0;
            if (character.Progression.ClassLevels[Cleric] > 0)
            {
                count = (byte)DeityRules.SpecialListAllowance(character.Identity.Deity);
            }

            foreach (var value in memorized)
            {
                if ((value & 0x7F) is > 100 and < 108)
                {
                    count = unchecked((byte)(count - 1));
                }
            }

            return count;
        }

        byte taken = 0;
        foreach (var value in memorized)
        {
            if (value > 0 && SpellTable.Get((byte)(value & 0x7F)) is { } row && row.Level == spellLevel && row.CastClass == spellClass)
            {
                taken++;
            }
        }

        used = taken;
        var slots = Slots(block, spellClass, spellLevel);
        return (byte)(slots - Math.Min(taken, slots));
    }

    /// <summary>spells^.slots[class, level]: 0 for a level or class past the table (the source reads past it).</summary>
    // SOURCE DEFECT (C# requirement): camp.pas:211-247 and 504-509 index the slot table with a spell's class and level unchecked; a level
    // of 0 or a class past 3 reads outside it, which reads 0 here.
    public static byte Slots(SpellBlock block, int spellClass, int level) =>
        spellClass is >= 0 and < SpellBlock.SpellClassCount && level is >= 1 and <= SpellBlock.SpellLevelCount
        && spellClass < block.Slots.Count && level - 1 < block.Slots[spellClass].Count
            ? block.Slots[spellClass][level - 1]
            : (byte)0;

    /// <summary>
    /// camp.pas:CanDoSpellActivity (249-): the area's anti-magic flag blocks casting; animated or disabled characters can do none of them.
    /// </summary>
    /// <returns>The message to print for the character when it cannot, else null.</returns>
    // Unimplemented: printing the message (CharHlp.PrintCreatureMessage, row 10, with a pause).
    public static string? CanDoSpellActivity(DeathKnightsCharacter character, SpellActivity activity, bool antiMagic)
    {
        if (activity == SpellActivity.Cast && antiMagic)
        {
            return AntiMagicMessage;
        }

        if (character.Status == CreatureStatus.Animated || !character.Enabled)
        {
            return IncapacitatedPrefix + activity switch
            {
                SpellActivity.Cast => CastingSuffix,
                SpellActivity.Memorize => MemorizingSuffix,
                _ => ScribingSuffix,
            };
        }

        return null;
    }

    /// <summary>
    /// camp.pas:DisplaySpellSlots (301-): the free slots by type and level, and a magic-user's bonus slots from its robe's moon (one at phase
    /// 1, two at phase 2, less the slots already used beyond the normal count).
    /// </summary>
    /// <param name="robeMoonPhase">zone0^.ecl[robeOrder + $4CF8]: <see cref="MoonCalendar.RobeMoon"/>.</param>
    // Unimplemented: the drawing of the rows.
    public static SlotDisplay DisplaySpellSlots(DeathKnightsCharacter character, byte robeMoonPhase)
    {
        var available = new bool[4];
        var text = Enumerable.Range(0, 4).Select(_ => Enumerable.Repeat(" ", 8).ToArray()).ToArray();
        if (character.Spells is not { } block)
        {
            return new SlotDisplay(false, available, text, 0);
        }

        var any = false;
        for (var type = 0; type <= 3; type++)
        {
            if (type == 2)
            {
                if (character.Progression.ClassLevels[Cleric] > 0 && DeityRules.GrantsClericSpells(character.Identity.Deity))
                {
                    available[2] = true;
                    any = true;
                }

                var specialLeft = SpellSlotsRemaining(character, 0, 2, out _);
                text[2][0] = specialLeft > 0 || any ? specialLeft.ToString() : " ";
            }
            else
            {
                for (var level = 1; level <= 8; level++)
                {
                    text[type][level - 1] = SpellSlotsRemaining(character, level, type, out _).ToString();
                    if (Slots(block, type, level) == 0)
                    {
                        text[type][level - 1] = " ";
                    }
                    else
                    {
                        available[type] = true;
                        any = true;
                    }
                }
            }
        }

        var bonus = 0;
        if (character.Progression.ClassLevels[Mage] > 0 && character.Identity.RobeOrder > 0)
        {
            bonus = MoonCalendar.BonusSpells(robeMoonPhase);
            if (bonus > 0)
            {
                for (var level = 1; level <= 8; level++)
                {
                    var mageSlots = Slots(block, 3, level);
                    SpellSlotsRemaining(character, level, 3, out var mageUsed);
                    if (mageSlots < mageUsed)
                    {
                        if (mageUsed - mageSlots > bonus)
                        {
                            bonus = 0;
                        }
                        else
                        {
                            bonus -= mageUsed - mageSlots;
                        }
                    }
                }
            }

            if (bonus > 0)
            {
                any = true;
            }
        }

        return new SlotDisplay(any, available, text, bonus);
    }

    /// <summary>camp.pas:RestForSpellPrep (390-): each member's preparation time (stored in its spellPrep); the longest sets the rest time.</summary>
    public static void SpellPrepRestTime(IList<DeathKnightsCharacter> party, ushort[] restTime)
    {
        ushort longest = 0;
        for (var i = 0; i < party.Count; i++)
        {
            var minutes = SpellPrepTime(party[i]);
            if (longest < minutes)
            {
                longest = minutes;
            }
        }

        SetRestTime(restTime, longest);
    }

    /// <summary>camp.pas:RestForSpellPrep (390-), ComputeFixTime and ComputeCureTime: minutes into hours, tens of minutes and minutes.</summary>
    public static void SetRestTime(ushort[] restTime, int minutes)
    {
        restTime[3] = (ushort)(minutes / 60);
        restTime[2] = (ushort)((minutes - 60 * restTime[3]) / 10);
        restTime[1] = (ushort)(minutes % 10);
    }

    /// <summary>camp.pas:SortMemorizedSpells (413-): the memorized spells in order of id (bit 7 ignored), as the source's selection sort.</summary>
    public static void SortMemorizedSpells(DeathKnightsCharacter character)
    {
        if (character.Spells is not { } block)
        {
            return;
        }

        var bytes = MemorizedBytes(block);
        for (var i = 0; i <= 72; i++)
        {
            for (var j = i; j <= 73; j++)
            {
                if ((bytes[i] & 0x7F) > (bytes[j] & 0x7F))
                {
                    (bytes[i], bytes[j]) = (bytes[j], bytes[i]);
                }
            }
        }

        character.Spells = WithMemorized(block, bytes);
    }

    /// <summary>
    /// camp.pas:CampMemorizeMenu (433-): adds a spell as pending while its level and type have a free slot, or it is a magic-user spell and
    /// a bonus slot remains. The special type sets GDVars.specialSpellSelection.
    /// </summary>
    /// <returns>Whether the spell was added.</returns>
    // SOURCE DEFECT (C# requirement): camp.pas:466-470 search for a free slot with no limit; with all 74 taken it runs off the table. Nothing is added.
    public static bool TryMemorize(DeathKnightsCharacter character, byte spellId, int bonusSpellSlots, out bool special)
    {
        special = false;
        var row = SpellTable.Get(spellId) ?? default;
        if (character.Spells is not { } block ||
            (SpellSlotsRemaining(character, row.Level, row.CastClass, out _) == 0 && !(row.CastClass == 3 && bonusSpellSlots > 0)))
        {
            return false;
        }

        special = row.CastClass == 2;
        var bytes = MemorizedBytes(block);
        var free = Array.IndexOf(bytes, (byte)0);
        if (free < 0)
        {
            return false;
        }

        bytes[free] = unchecked((byte)(spellId + 0x80));
        character.Spells = WithMemorized(block, bytes);
        SortMemorizedSpells(character);
        return true;
    }

    /// <summary>
    /// camp.pas:CampScribeMenu (489-): marks a scroll spell as pending for scribing: refused when known or already pending, or when the character has
    /// no slot of its level and type. It marks the first unmarked spell byte equal to the spell on a readable scroll (CA-D9).
    /// </summary>
    public static ScribeResult TryMarkScribe(DeathKnightsCharacter character, byte spellId)
    {
        if (character.Spells is not { } block)
        {
            return ScribeResult.CannotScribe;
        }

        if (spellId >= 1 && spellId <= block.Known.Count && block.Known[spellId - 1] != 0)
        {
            return ScribeResult.AlreadyKnown;
        }

        foreach (var item in character.Items)
        {
            if (ItemRules.ItemReadable(item) && item.ScrollSpells is { } list
                && list.Take(3).Any(s => s.Pending && (s.Spell & 0x7F) == spellId))
            {
                return ScribeResult.AlreadyScribing;
            }
        }

        var row = SpellTable.Get(spellId) ?? default;
        if (Slots(block, row.CastClass, row.Level) == 0)
        {
            return ScribeResult.CannotScribe;
        }

        var items = character.Items.ToList();
        for (var at = 0; at < items.Count; at++)
        {
            // DECIDED (user, 2026-12-23, Fix; CA-D9): camp.pas:536-546 mark the first item of any kind whose overlaid spell bytes match, though the
            // "already scribing" check above looks only at readable scrolls; only a readable scroll is marked here.
            if (!ItemRules.ItemReadable(items[at]) || items[at].ScrollSpells is not { } list)
            {
                continue;
            }

            var index = list.Take(3).ToList().FindIndex(s => !s.Pending && s.Spell == spellId);
            if (index >= 0)
            {
                var spells = list.ToArray();
                spells[index] = spells[index].With(_w => { _w.Pending = true; });
                items[at] = items[at].With(_w => { _w.ScrollSpells = spells; });
                character.Items = items;
                return ScribeResult.Marked;
            }
        }

        return ScribeResult.NotOnAnItem;
    }

    private static readonly HashSet<byte> SpellEffects =
    [
        1, 5, 8, 10, 11, 12, 14, 16, 17, 19, 20, 21, 22, 23, 24, 25, 28, 29, 32, 33, 34, 36, 37, 38, 39, 41, 42, 45, 46, 49, 51, 52, 53, 59, 63,
    ];

    private static readonly Dictionary<byte, string> EffectLabels = new()
    {
        [2] = "olin's quaterstaff", [4] = "Dispel Evil", [9] = "Boots Of Speed", [27] = "Fumbling", [31] = "Helpless", [35] = "Confused",
        [44] = "Cause Disease", [50] = "Hot Fire Shield", [54] = "Cold Fire Shield", [55] = "Poisoned", [60] = "iron skin",
        [61] = "Fire Resistance", [68] = "enfeebled", [69] = "invisible to animals", [71] = "Invisible", [72] = "Camouflaged",
        [73] = "protected from dragon breath", [74] = "fire touch", [77] = "berserk", [89] = "Displaced",
    };

    /// <summary>
    /// camp.pas:CampDisplayMenu (572-): the list of spell effects on each party member under the member's name. Spell effects show the name of
    /// the first spell (1..63) producing them, or "Funky--id" when none does; other visible effects have fixed labels, the rest are hidden.
    /// </summary>
    /// <returns>Rows of (text, heading), starting with a blank heading.</returns>
    // SOURCE DEFECT: camp.pas:572-590 label the effects 61, 68, 69, 71 and 72 as other effects than those ids carry (feeblemindedness, a
    // two-level drain, a paralyzing touch, spell reflection and frightening adjacent foes); ported as they are.
    public static List<(string Text, bool Heading)> SpellEffectRows(IEnumerable<DeathKnightsCharacter> party)
    {
        var rows = new List<(string, bool)> { (" ", true) };
        foreach (var member in party)
        {
            var count = 0;
            rows.Add((member.Identity.Name, true));
            foreach (var effect in member.Effects)
            {
                string? name = null;
                if (SpellEffects.Contains(effect.Id))
                {
                    for (byte spell = 1; spell <= 63 && name is null; spell++)
                    {
                        if (SpellTable.Get(spell)?.EffectId == effect.Id)
                        {
                            name = SpellNames.Get(spell);
                        }
                    }

                    name ??= "Funky--" + effect.Id;
                }
                else if (EffectLabels.TryGetValue(effect.Id, out var label))
                {
                    name = label;
                }

                if (name is not null)
                {
                    count++;
                    rows.Add((" " + name, false));
                }
            }

            if (count == 0)
            {
                rows.Add((" <No Spell Effects>", false));
            }

            rows.Add((" ", true));
        }

        return rows;
    }

    /// <summary>camp.pas:OrderMoveUp (700-): the member at <paramref name="index"/> moves one place earlier; the first moves to the end.</summary>
    /// <returns>Its new place.</returns>
    public static int OrderMoveUp<T>(IList<T> party, int index)
    {
        var member = party[index];
        party.RemoveAt(index);
        var to = index == 0 ? party.Count : index - 1;
        party.Insert(to, member);
        return to;
    }

    /// <summary>camp.pas:OrderMoveDown (731-): one place later; the last moves to the front.</summary>
    /// <returns>Its new place.</returns>
    public static int OrderMoveDown<T>(IList<T> party, int index)
    {
        var member = party[index];
        party.RemoveAt(index);
        var to = index == party.Count ? 0 : index + 1;
        party.Insert(to, member);
        return to;
    }

    /// <summary>camp.pas:CampDifficultyMenu (823-): the level picked (the menu's 0..4) is stored as 1..5; an extended key leaves it.</summary>
    public static byte NextDifficulty(byte current, byte choice, bool extendedKey) =>
        !extendedKey && choice < 5 ? (byte)(choice + 1) : current;

    /// <summary>
    /// camp.pas:CampSpeedMenu (843-): steps the game delay (0 fastest to 9 slowest) with Faster (0), Slower (1) or the arrow keys.
    /// </summary>
    /// <param name="choice">The menu's choice, or the extended key (<paramref name="key"/> says which).</param>
    /// <returns>The new delay and whether the menu is done (choice 2, or Escape).</returns>
    public static (byte Delay, bool Done) StepGameSpeed(byte delay, int choice, bool extendedKey, RestMenuKey key)
    {
        if (extendedKey)
        {
            switch (key)
            {
                case RestMenuKey.Down when delay > 0:
                    delay--;
                    break;
                case RestMenuKey.Up when delay < 9:
                    delay++;
                    break;
            }

            return (delay, key == RestMenuKey.Escape);
        }

        return choice switch
        {
            0 => ((byte)(delay - 1), false),
            1 => ((byte)(delay + 1), false),
            _ => (delay, choice == 2),
        };
    }

    /// <summary>camp.pas:CampDropMenu (799-): the farewell the dropped member says: by whether it is enabled.</summary>
    // Unimplemented: the menus, CharGen.RemoveCreature (D6) and the quit to DOS for the last member.
    public static string DropFarewell(DeathKnightsCharacter character) => character.Enabled ? FarewellEnabled : FarewellDisabled;

    /// <summary>camp.pas:CampMainMenu (954-): the save counter: true when this save needs the rule-book check (every tenth); the counter then restarts.</summary>
    // Unimplemented: camp.pas:98-165 RuleBookCheck, the copy-protection question; the check passes without a question until the user decides.
    public static bool CountSave(ref byte quitCounter)
    {
        quitCounter++;
        if (quitCounter >= 10)
        {
            quitCounter = 0;
            return true;
        }

        return false;
    }
}
