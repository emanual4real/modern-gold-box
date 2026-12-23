using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class CharacterRecordMapper
{
    private const int ArmorClassOffset = 60;
    private const byte PendingSpellFlag = 0x80;
    private const byte SpellIdMask = 0x7F;

    public Character ToDomain(CharacterRecordDto record, CharacterId id)
    {
        ArgumentNullException.ThrowIfNull(record);
        var identity = new CharacterIdentity(
            id,
            record.Name.Value,
            ReadEnum<Race>(record.Race),
            ReadEnum<CharacterClass>(record.CharacterClass),
            record.Gender,
            record.Alignment)
        {
            KnightOrder = record.KnightOrder,
            Deity = record.Deity,
            RobeOrder = record.RobeOrder,
            Age = record.Age,
            CreatureId = record.CreatureId,
            CharacterType = record.CharacterType,
        };
        identity.SetNpc(record.Npc);
        var abilities = ReadAbilities(record);
        var spells = ReadSpells(record);
        var character = new Character(identity, abilities, spells)
        {
            Money = ReadMoney(record),
            Status = ReadEnum<CreatureStatus>(record.Status),
            InPlay = record.InPlay != 0,
            CurrentHitPoints = record.CurrentHitPoints,
            MaximumHitPoints = record.MaximumHitPoints,
            Progression = ReadProgression(record),
            Appearance = ReadAppearance(record),
        };
        ReadRuntimeState(record, character.Runtime);
        ReadSavingThrows(record, character.SavingThrows);
        ReadSpellSlots(record, character.SpellSlots);

        return character;
    }

    public CharacterRecordDto ToRecord(Character character, CharacterRecordDto? preservation = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        var record = preservation?.CreateCopy()
            ?? new CharacterRecordDto(new byte[CharacterRecordCodec.SerializedLength]);

        record.WriteName(PascalString15.Create(character.Identity.Name));
        record.WriteByte(90, unchecked((byte)(sbyte)character.Identity.Race));
        record.WriteByte(91, unchecked((byte)(sbyte)character.Identity.CharacterClass));
        record.WriteByte(92, character.Identity.KnightOrder);
        record.WriteByte(93, unchecked((byte)character.Identity.Deity));
        record.WriteByte(94, character.Identity.RobeOrder);
        record.WriteUInt16(96, character.Identity.Age);
        record.WriteByte(231, character.Identity.Npc);
        record.WriteByte(277, character.Identity.CreatureId);
        record.WriteByte(319, character.Identity.CharacterType);
        record.WriteByte(265, unchecked((byte)character.Identity.Gender));
        record.WriteByte(266, unchecked((byte)character.Identity.Alignment));
        record.WriteByte(392, (byte)character.Status);        record.WriteByte(393, character.InPlay ? (byte)1 : (byte)0);        record.WriteByte(407, character.CurrentHitPoints);
        WriteRuntimeState(record, character.Runtime);
        WriteSpellSlots(record, character.SpellSlots);
        record.WriteByte(98, character.MaximumHitPoints);
        WriteAbilities(record, character.Abilities);
        WriteSpells(record, character.Spells);
        WriteMoney(record, character.Money);
        WriteProgression(record, character.Progression);
        WriteAppearance(record, character.Appearance);
        WriteSavingThrows(record, character.SavingThrows);
        return record;
    }

    private static void ReadSavingThrows(
        CharacterRecordDto record,
        SavingThrowState savingThrows)
    {
        for (var index = 0; index < savingThrows.Values.Count; index++)
        {
            savingThrows.Set(index, record.ReadByte(208 + index));
        }

        savingThrows.Bonus = unchecked((sbyte)record.ReadByte(380));
    }

    private static void WriteSavingThrows(
        CharacterRecordDto record,
        SavingThrowState savingThrows)
    {
        for (var index = 0; index < savingThrows.Values.Count; index++)
        {
            record.WriteByte(208 + index, savingThrows.Get(index));
        }

        record.WriteByte(380, unchecked((byte)savingThrows.Bonus));
    }

    private static AbilityScores ReadAbilities(CharacterRecordDto record)
    {
        var abilities = new AbilityScores();
        for (var index = 0; index < 6; index++)
        {
            abilities[(Ability)index] = new(record.ReadByte(16 + index * 2), record.ReadByte(17 + index * 2));
        }

        return abilities;
    }

    private static void WriteAbilities(CharacterRecordDto record, AbilityScores abilities)
    {
        for (var index = 0; index < 6; index++)
        {
            var score = abilities[(Ability)index];
            record.WriteByte(16 + index * 2, score.Base);
            record.WriteByte(17 + index * 2, score.Current);
        }
    }

    private static SpellbookState ReadSpells(CharacterRecordDto record)
    {
        var spells = new SpellbookState { SpellPreparation = record.SpellPreparation };
        for (var slot = 0; slot < 58; slot++)
        {
            var value = record.Memorized.Span[slot];
            if ((value & SpellIdMask) != 0)
            {
                spells.SetMemorized(
                    slot,
                    SpellId.FromChampions((byte)(value & SpellIdMask)),
                    (value & PendingSpellFlag) != 0);
            }
        }

        for (var index = 0; index < 107; index++)
        {
            if (record.KnownSpells.Span[index] != 0)
            {
                spells.SetKnown(SpellId.FromChampions((byte)(index + 1)), true);
            }
        }

        return spells;
    }

    private static void WriteSpells(CharacterRecordDto record, SpellbookState spells)
    {
        Span<byte> memorized = stackalloc byte[58];
        for (var slot = 0; slot < memorized.Length; slot++)
        {
            var spell = spells.Memorized[slot];
            if (spell is not null)
            {
                memorized[slot] = (byte)(spell.Spell.ChampionsNumber | (spell.Pending ? PendingSpellFlag : 0));
            }
        }

        Span<byte> known = stackalloc byte[107];
        for (var index = 0; index < known.Length; index++)
        {
            known[index] = spells.Known[index] ? (byte)1 : (byte)0;
        }

        record.WriteByte(88, unchecked((byte)spells.SpellPreparation));
        record.WriteBytes(30, memorized);
        record.WriteBytes(99, known);
    }

    private static Money ReadMoney(CharacterRecordDto record)
    {
        var values = new ushort[7];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = record.ReadUInt16(235 + index * sizeof(ushort));
        }

        return new(values[0], values[1], values[2], values[3], values[4], values[5], values[6]);
    }

    private static CharacterProgression ReadProgression(CharacterRecordDto record)
    {
        var progression = new CharacterProgression
        {
            BaseExceptionalStrength = record.ReadByte(29),
            ExceptionalStrength = record.ReadByte(28),
            LevelBucket = record.LevelBucket,
            BaseThac0 = record.BaseThac0,
            HighestLevel = record.HighestLevel,
            DualClassThreshold = record.DualClassThreshold,
            DrainedLevels = record.DrainedLevels,
            DrainedHitPoints = record.DrainedHitPoints,
            MovementBase = record.MovementBase,
            BaseArmorClass = DecodeArmorClass(record.BaseArmorClass),
            UsesStrength = record.UsesStrength != 0,
            RolledHitPoints = record.RolledHitPoints,
            Experience = record.Experience,
            ExperienceAward = record.ExperienceAward,
            ExperienceBonusPerHitPoint = record.ExperienceBonusPerHitPoint,
        };

        for (var index = 0; index < 8; index++)
        {
            progression.SetClassLevel(index, unchecked((sbyte)record.ReadByte(249 + index)));
            progression.SetEarlierClassLevel(
                index,
                unchecked((sbyte)record.ReadByte(257 + index)));
        }

        return progression;
    }

    private static void WriteProgression(CharacterRecordDto record, CharacterProgression progression)
    {
        record.WriteByte(29, progression.BaseExceptionalStrength);
        record.WriteByte(28, progression.ExceptionalStrength);
        record.WriteByte(95, progression.LevelBucket);
        record.WriteByte(89, progression.BaseThac0);
        record.WriteByte(213, progression.MovementBase);
        record.WriteByte(214, unchecked((byte)progression.HighestLevel));
        record.WriteByte(215, unchecked((byte)progression.DualClassThreshold));
        record.WriteByte(216, progression.DrainedLevels);
        record.WriteByte(217, progression.DrainedHitPoints);
        record.WriteByte(275, EncodeArmorClass(progression.BaseArmorClass));
        record.WriteByte(276, progression.UsesStrength ? (byte)1 : (byte)0);
        record.WriteByte(283, progression.RolledHitPoints);
        WriteInt32(record, 278, progression.Experience);
        record.WriteUInt16(304, progression.ExperienceAward);
        record.WriteByte(306, progression.ExperienceBonusPerHitPoint);

        Span<byte> levels = stackalloc byte[8];
        Span<byte> earlierLevels = stackalloc byte[8];
        for (var index = 0; index < levels.Length; index++)
        {
            levels[index] = unchecked((byte)progression.ClassLevels[index]);
            earlierLevels[index] = unchecked((byte)progression.EarlierClassLevels[index]);
        }

        record.WriteBytes(249, levels);
        record.WriteBytes(257, earlierLevels);
    }

    private static void ReadRuntimeState(
        CharacterRecordDto record,
        CharacterRuntimeState state)
    {
        state.LevelUndead = record.LevelUndead;
        state.AttackLevel = record.AttackLevel;
        state.Modified = record.Modified;
        state.Attacks = record.ReadByte(267);
        state.SecondaryAttacks = record.ReadByte(268);
        for (var index = 0; index < 2; index++)
        {
            state.SetUnarmedProfile(
                index,
                record.ReadByte(269 + index),
                record.ReadByte(271 + index),
                unchecked((sbyte)record.ReadByte(273 + index)));
            state.SetCurrentProfile(
                index,
                record.ReadByte(399 + index),
                record.ReadByte(401 + index),
                record.ReadByte(403 + index),
                unchecked((sbyte)record.ReadByte(405 + index)));
        }

        state.ClassMask = record.ReadByte(282);
        state.HandsEquipped = record.ReadByte(379);
        state.SaveBonus = unchecked((sbyte)record.ReadByte(380));
        state.Encumbrance = record.ReadUInt16(381);
        state.MagicResistance = record.ReadByte(391);
        state.TargetFlags = record.ReadByte(320);
        state.ItemCount = record.ReadByte(322);
        state.Hostile = record.Hostile;
        state.QuickFight = record.QuickFight;
        state.AdjustedThac0 = record.AdjustedThac0;
        state.FrontArmorClass = DecodeArmorClass(record.FrontArmorClass);
        state.RearArmorClass = DecodeArmorClass(record.RearArmorClass);
        state.CurrentMovement = record.CurrentMovement;
        for (var index = 0; index < 8; index++)
        {
            state.SetThiefSkill(
                index,
                record.ThiefSkills.Span[index]);
        }
    }

    private static void WriteRuntimeState(
        CharacterRecordDto record,
        CharacterRuntimeState state)
    {
        record.WriteByte(218, unchecked((byte)state.LevelUndead));
        record.WriteByte(206, state.AttackLevel);
        record.WriteBytes(
            219,
            state.ThiefSkills.Select(value => value).ToArray());
        record.WriteByte(232, state.Modified);
        record.WriteByte(267, state.Attacks ?? 0);
        record.WriteByte(268, state.SecondaryAttacks);
        for (var index = 0; index < 2; index++)
        {
            record.WriteByte(
                269 + index,
                state.UnarmedRolls[index]);
            record.WriteByte(
                271 + index,
                state.UnarmedDice[index]);
            record.WriteByte(
                273 + index,
                unchecked((byte)state.UnarmedModifiers[index]));
            record.WriteByte(
                399 + index,
                state.CurrentAttacks[index]);
            record.WriteByte(
                401 + index,
                state.CurrentRolls[index]);
            record.WriteByte(
                403 + index,
                state.CurrentDice[index]);
            record.WriteByte(
                405 + index,
                unchecked((byte)state.CurrentModifiers[index]));
        }

        record.WriteByte(282, state.ClassMask);
        record.WriteByte(379, state.HandsEquipped);
        record.WriteByte(380, unchecked((byte)state.SaveBonus));
        record.WriteUInt16(381, state.Encumbrance);
        record.WriteByte(391, state.MagicResistance);
        record.WriteByte(320, state.TargetFlags);
        record.WriteByte(322, state.ItemCount);
        record.WriteByte(394, unchecked((byte)state.Hostile));
        record.WriteByte(395, state.QuickFight);
        record.WriteByte(396, state.AdjustedThac0 ?? 0);
        if (state.FrontArmorClass is { } frontArmorClass)
        {
            record.WriteByte(397, EncodeArmorClass(frontArmorClass));
        }

        if (state.RearArmorClass is { } rearArmorClass)
        {
            record.WriteByte(398, EncodeArmorClass(rearArmorClass));
        }

        record.WriteByte(408, state.CurrentMovement ?? 0);
    }

    private static int DecodeArmorClass(byte storedValue) =>
        ArmorClassOffset - storedValue;

    private static byte EncodeArmorClass(int armorClass) =>
        checked((byte)(ArmorClassOffset - armorClass));

    private static void ReadSpellSlots(
        CharacterRecordDto record,
        SpellSlotState slots)
    {
        for (byte spellClass = 0; spellClass < 4; spellClass++)
        {
            for (byte spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                slots.Set(
                    spellClass,
                    spellLevel,
                    record.ReadByte(
                        284 + spellClass * 5 + spellLevel - 1));
            }
        }
    }

    private static void WriteSpellSlots(
        CharacterRecordDto record,
        SpellSlotState slots)
    {
        for (byte spellClass = 0; spellClass < 4; spellClass++)
        {
            for (byte spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                record.WriteByte(
                    284 + spellClass * 5 + spellLevel - 1,
                    slots.Get(spellClass, spellLevel));
            }
        }
    }

    private static CharacterAppearance ReadAppearance(CharacterRecordDto record)
    {
        var appearance = new CharacterAppearance
        {
            IconDimensions = record.IconDimensions,
            IconHead = record.IconHead,
            IconBody = record.IconBody,
            IconSize = record.IconSize,
            PartyOrder = record.OrderNumber,
        };

        for (var index = 0; index < 6; index++)
        {
            appearance.SetIconColor(index, record.IconColors.Span[index]);
        }

        return appearance;
    }

    private static void WriteAppearance(CharacterRecordDto record, CharacterAppearance appearance)
    {
        record.WriteByte(207, appearance.IconDimensions);
        record.WriteByte(309, appearance.IconHead);
        record.WriteByte(310, appearance.IconBody);
        record.WriteByte(311, appearance.PartyOrder);
        record.WriteByte(312, appearance.IconSize);
        for (var index = 0; index < 6; index++)
        {
            record.WriteByte(313 + index, appearance.IconColors[index]);
        }
    }

    private static void WriteInt32(CharacterRecordDto record, int offset, int value)
    {
        Span<byte> data = stackalloc byte[sizeof(int)];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data, value);
        record.WriteBytes(offset, data);
    }

    private static void WriteMoney(CharacterRecordDto record, Money money)
    {
        ushort[] values =
        [
            CheckedWord(money.Silver),
            CheckedWord(money.Copper),
            CheckedWord(money.Bronze),
            CheckedWord(money.Platinum),
            CheckedWord(money.Steel),
            CheckedWord(money.Gems),
            CheckedWord(money.Jewelry),
        ];

        for (var index = 0; index < values.Length; index++)
        {
            record.WriteUInt16(235 + index * sizeof(ushort), values[index]);
        }
    }

    private static ushort CheckedWord(long value)
    {
        if (value is < 0 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "The legacy character format supports 0..65535.");
        }

        return (ushort)value;
    }

    private static T ReadEnum<T>(int value)
        where T : struct, Enum
    {
        var enumValue = (T)Enum.ToObject(typeof(T), value);
        if (!Enum.IsDefined(enumValue))
        {
            throw new FormatException($"Value {value} is not a supported {typeof(T).Name} identifier.");
        }

        return enumValue;
    }
}
