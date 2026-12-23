using Krynn.Core.Characters;
namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>What Modify Character puts back on Escape or Exit (chargen.pas:935-940).</summary>
public sealed record ModifySnapshot(IReadOnlyList<byte> Abilities, byte ExceptionalStrength, byte MaximumHitPoints, string Name);

/// <summary>The name field of Modify Character: a cursor over the name, 1-based as the source's (chargen.pas:944-1017).</summary>
public sealed record NameEdit(string Name, int Cursor)
{
    public const int Longest = 15;

    /// <summary>chargen.pas:978-985: a character from space to z goes at the cursor; the name grows by a space when the cursor passes its end.</summary>
    public NameEdit Type(char key)
    {
        if (key is < ' ' or > 'z' || Cursor > Longest)
        {
            return this;
        }
        var name = Name.PadRight(Cursor);
        var chars = name.ToCharArray();
        chars[Cursor - 1] = key;
        var cursor = Math.Min(Cursor + 1, Longest);
        var result = new string(chars);
        if (cursor > result.Length)
        {
            result += ' ';
        }
        return new NameEdit(result, cursor);
    }

    /// <summary>chargen.pas:966-977: the character at the cursor is taken out (not the first column), and the cursor stays inside the name.</summary>
    public NameEdit Backspace()
    {
        if (Cursor <= 1 || Cursor > Name.Length)
        {
            return this;
        }
        var name = Name.Remove(Cursor - 2, 1);
        return new NameEdit(name, Cursor > name.Length ? name.Length : Cursor);
    }

    /// <summary>chargen.pas:1000-1017: Delete in a name of two or more characters takes the last one at the end and else the one under the cursor.</summary>
    public NameEdit Delete()
    {
        if (Name.Length <= 1)
        {
            return this;
        }
        if (Cursor == Name.Length)
        {
            return new NameEdit(Name[..^1], Name.Length - 1);
        }
        return Cursor < 1 || Cursor > Name.Length ? this : this with { Name = Name.Remove(Cursor - 1, 1) };
    }
}

/// <summary>chargen.pas:ModifyCharacterMenu (894-1198): the rules of setting a new character's abilities and hit points by hand.</summary>
public static class CharacterModification
{
    private const int Strength = 0, Intelligence = 1, Wisdom = 2, Dexterity = 3, Constitution = 4, Charisma = 5;
    private const int Fighter = 2, Paladin = 3, Ranger = 4, Knight = 7;

    /// <summary>The field of the hit points, after the six abilities and the name (chargen.pas:911).</summary>
    public const int HitPointsField = 7;

    public const int NameField = 6;

    /// <summary>chargen.pas:929-934: only a character whose experience is still one of the three starting amounts (210003, 105002, 70001) can be modified; a created character keeps it.</summary>
    public static bool IsModifiable(DeathKnightsCharacter character) =>
        character.Progression.Experience is 210003 or 105002 or 70001;

    public static ModifySnapshot Snapshot(DeathKnightsCharacter character) =>
        new(character.Abilities.Select(score => score.Current).ToArray(), character.ExceptionalStrength, character.HitPoints.Maximum, character.Identity.Name);

    /// <summary>chargen.pas:1032-1043 and 1156-1166: the saved values back, the hit points full.</summary>
    public static DeathKnightsCharacter Restore(DeathKnightsCharacter character, ModifySnapshot saved)
    {
        var abilities = character.Abilities.Select((score, index) => score with { Current = saved.Abilities[index] }).ToArray();
        return character with
        {
            Abilities = abilities,
            ExceptionalStrength = saved.ExceptionalStrength,
            HitPoints = character.HitPoints with { Maximum = saved.MaximumHitPoints, Current = saved.MaximumHitPoints },
            Identity = character.Identity with { Name = saved.Name },
        };
    }

    private static DeathKnightsCharacter WithScore(DeathKnightsCharacter character, int stat, int value)
    {
        var abilities = character.Abilities.ToArray();
        abilities[stat] = abilities[stat] with { Current = (byte)value };
        return character with { Abilities = abilities };
    }

    private static DeathKnightsCharacter WithHitPoints(DeathKnightsCharacter character, int maximum) =>
        character with { HitPoints = character.HitPoints with { Maximum = (byte)maximum, Current = (byte)maximum } };

    private static int ClassMinimum(DeathKnightsCharacter character, int stat) =>
        CharacterCreation.ClassStatMinimums[(byte)character.Identity.CharacterClass][stat];

    /// <summary>chargen.pas:1044-1112 (Subtract): an ability down one, kept at its race and class minimums, or the maximum hit points down one.</summary>
    public static DeathKnightsCharacter Subtract(DeathKnightsCharacter character, int field)
    {
        if (field == HitPointsField)
        {
            var maximum = character.HitPoints.Maximum - 1;
            return WithHitPoints(character, Math.Max(maximum, CharGenRules.HpMinimum(character)));
        }
        if (field > Charisma)
        {
            return character;
        }
        var race = character.Identity.Race;
        var value = character.Abilities[field].Current - 1;
        var exceptional = character.ExceptionalStrength;
        if (field == Strength)
        {
            if (exceptional > 0)
            {
                exceptional--;
                value++;
            }
            else
            {
                value = Math.Max(value, CharacterCreation.StrengthRange(race, character.Identity.Gender).Minimum);
            }
        }
        else if (field == Charisma && race == Race.MountainDwarf && character.Identity.CharacterClass == CharacterClass.Paladin)
        {
            value = Math.Max(value, 17);
        }
        else
        {
            value = Math.Max(value, CharacterCreation.AbilityRange(race, field).Minimum);
        }
        value = Math.Max(value, ClassMinimum(character, field));
        var result = WithScore(character, field, value) with { ExceptionalStrength = exceptional };
        if (field == Wisdom)
        {
            result = ResetFirstClericSlot(result);
        }
        if (field == Constitution)
        {
            var cap = ClassCalculator.HitPointCap(result);
            result = WithHitPoints(result, Math.Min(result.HitPoints.Maximum, (int)cap));
        }
        return result;
    }

    /// <summary>chargen.pas:1115-1180 (Add): an ability up one, kept at its race maximum, or the maximum hit points up one (at most the cap).</summary>
    public static DeathKnightsCharacter Add(DeathKnightsCharacter character, int field)
    {
        if (field == HitPointsField)
        {
            var maximum = character.HitPoints.Maximum + 1;
            return WithHitPoints(character, Math.Min(maximum, (int)ClassCalculator.HitPointCap(character)));
        }
        if (field > Charisma)
        {
            return character;
        }
        var race = character.Identity.Race;
        var value = character.Abilities[field].Current + 1;
        var exceptional = character.ExceptionalStrength;
        if (field == Strength)
        {
            var (_, maximum) = CharacterCreation.StrengthRange(race, character.Identity.Gender);
            if (value > maximum)
            {
                var levels = character.Progression.ClassLevels;
                if (value > 18 && (levels[Fighter] > 0 || levels[Knight] > 0 || levels[Paladin] > 0 || levels[Ranger] > 0)
                    && CharacterCreation.ExceptionalMaximum(race, character.Identity.Gender) > exceptional)
                {
                    exceptional++;
                }
                value = maximum;
            }
        }
        else if (field == Charisma && race == Race.MountainDwarf && character.Identity.CharacterClass == CharacterClass.Paladin)
        {
            value = Math.Min(value, 17);
        }
        else
        {
            value = Math.Min(value, CharacterCreation.AbilityRange(race, field).Maximum);
        }
        var result = WithScore(character, field, value) with { ExceptionalStrength = exceptional };
        if (field == Wisdom)
        {
            result = ResetFirstClericSlot(result);
        }
        if (field == Constitution)
        {
            var minimum = CharGenRules.HpMinimum(result);
            result = WithHitPoints(result, Math.Max(result.HitPoints.Maximum, (int)minimum));
        }
        return result;
    }

    // chargen.pas:1074-1075 and 1135-1136: a cleric's first-level slots go back to one; the end of the modifying works the wisdom bonus out again.
    private static DeathKnightsCharacter ResetFirstClericSlot(DeathKnightsCharacter character)
    {
        if (character.Spells is not { } block || block.Slots[0][0] == 0)
        {
            return character;
        }
        var slots = block.Slots.Select(row => (IReadOnlyList<byte>)row.ToArray()).ToArray();
        var first = slots[0].ToArray();
        first[0] = 1;
        slots[0] = first;
        return character with { Spells = block with { Slots = slots } };
    }

    /// <summary>
    /// chargen.pas:1181-1215: the slots are worked out again, the hit points the Constitution bonus gives are taken off the maximum to give the
    /// base maximum, and the abilities as set become the base ones.
    /// </summary>
    // PORT DEFECT: chargen.pas:1181 calls RecalcClericSlots; the port works every slot out again from the levels (ClassCalculator.RecalcSpellSlots),
    // which gives a cleric the same slots and leaves a mage's as the levels make them.
    public static DeathKnightsCharacter Finish(DeathKnightsCharacter character)
    {
        var result = character;
        if (result.Spells is not null)
        {
            result = result with { Spells = ClassCalculator.RecalcSpellSlots(result) };
        }
        unchecked
        {
            byte total = 0;
            byte classes = 0;
            var levels = result.Progression.ClassLevels;
            for (var index = 0; index < 8; index++)
            {
                if (levels[index] <= 0)
                {
                    continue;
                }
                var adjustment = ClassCalculator.ClassConAdj(result, (byte)index);
                if ((byte)levels[index] < ClassTables.FirstFixedHpLevel[index])
                {
                    total += (byte)(adjustment * (index == Ranger ? levels[index] + 1 : levels[index]));
                }
                else
                {
                    total += (byte)(adjustment * (ClassTables.FirstFixedHpLevel[index] - 1));
                }
                classes++;
            }
            var average = classes == 0 ? (byte)0 : (byte)(total / classes);
            var hit = result.HitPoints with { BaseMaximum = (byte)(result.HitPoints.Maximum - average) };
            result = result with
            {
                HitPoints = hit,
                Abilities = result.Abilities.Select(score => score with { Base = score.Current }).ToArray(),
                BaseExceptionalStrength = result.ExceptionalStrength,
            };
        }
        return result;
    }
}
