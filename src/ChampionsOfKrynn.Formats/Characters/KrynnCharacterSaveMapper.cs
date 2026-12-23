using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>
/// Maps a domain <see cref="Character"/> to its JSON save and back. The
/// values it keeps are those the original character record kept, so a
/// loaded character equals the one the record path loaded.
/// </summary>
public sealed class KrynnCharacterSaveMapper
{
    // The record held an armor class as 60 minus the byte; an unset
    // (null) class was a 0 byte, which read back as 60
    // (CharacterRecordMapper.ArmorClassOffset). The same values are kept.
    private const int UnsetArmorClass = 60;
    private const int AbilityCount = 6;
    private const int MemorizedSlotCount = 58;
    private const int KnownSpellCount = 107;
    private const int ClassLevelCount = 8;
    private const int IconColorCount = 6;
    private const int SavingThrowCount = 5;
    private const int ThiefSkillCount = 8;
    private const int CombatProfileCount = 2;
    private const int SpellClassCount = 4;
    private const int SpellLevelCount = 5;

    public KrynnCharacterSave ToSave(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var identity = character.Identity;
        return new(
            new(
                identity.Name,
                identity.Race.ToString(),
                identity.CharacterClass.ToString(),
                identity.Gender,
                identity.Alignment,
                identity.KnightOrder,
                identity.Deity,
                identity.RobeOrder,
                identity.Age,
                identity.Npc,
                identity.CreatureId,
                identity.CharacterType),
            character.Status.ToString(),
            character.InPlay,
            character.CurrentHitPoints,
            character.MaximumHitPoints,
            Enumerable.Range(0, AbilityCount)
                .Select(index =>
                {
                    var ability = (Ability)index;
                    var score = character.Abilities[ability];
                    return new KrynnAbilitySave(
                        ability.ToString(),
                        score.Base,
                        score.Current);
                })
                .ToArray(),
            SaveSpells(character.Spells),
            Enumerable.Range(0, SpellClassCount)
                .Select(spellClass => (IReadOnlyList<byte>)Enumerable
                    .Range(1, SpellLevelCount)
                    .Select(level => character.SpellSlots.Get(
                        (byte)spellClass,
                        (byte)level))
                    .ToArray())
                .ToArray(),
            new(
                character.Money.Silver,
                character.Money.Copper,
                character.Money.Bronze,
                character.Money.Platinum,
                character.Money.Steel,
                character.Money.Gems,
                character.Money.Jewelry),
            SaveProgression(character.Progression),
            new(
                character.Appearance.IconDimensions,
                character.Appearance.IconHead,
                character.Appearance.IconBody,
                character.Appearance.IconSize,
                character.Appearance.PartyOrder,
                character.Appearance.IconColors.ToArray()),
            new(
                character.SavingThrows.Values.ToArray(),
                character.SavingThrows.Bonus),
            SaveRuntime(character.Runtime),
            character.Inventory.Select(SaveItem).ToArray(),
            character.Effects
                .Select(effect => new KrynnEffectSave(
                    KrynnMagicNames.Name(effect.Id),
                    effect.Duration,
                    effect.Strength,
                    effect.OnRemove))
                .ToArray());
    }

    /// <exception cref="InvalidDataException">A field is missing or out of range.</exception>
    public Character ToDomain(
        KrynnCharacterSave save,
        CharacterId id,
        Func<int, ItemId> itemIdFactory)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(itemIdFactory);
        try
        {
            return Build(save, id, itemIdFactory);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidOperationException or
                OverflowException or
                NullReferenceException or
                IndexOutOfRangeException)
        {
            throw new InvalidDataException(
                $"The character save is not valid: {exception.Message}",
                exception);
        }
    }

    private static Character Build(
        KrynnCharacterSave save,
        CharacterId id,
        Func<int, ItemId> itemIdFactory)
    {
        var saved = save.Identity;
        var identity = new CharacterIdentity(
            id,
            saved.Name,
            ParseEnum<Race>(saved.Race),
            ParseEnum<CharacterClass>(saved.CharacterClass),
            saved.Gender,
            saved.Alignment)
        {
            KnightOrder = saved.KnightOrder,
            Deity = saved.Deity,
            RobeOrder = saved.RobeOrder,
            Age = saved.Age,
            CreatureId = saved.CreatureId,
            CharacterType = saved.CharacterType,
        };
        identity.SetNpc(saved.Npc);

        var abilities = new AbilityScores();
        RequireCount(save.Abilities, AbilityCount, "abilities");
        for (var index = 0; index < AbilityCount; index++)
        {
            var ability = (Ability)index;
            var entry = save.Abilities[index];
            if (ParseEnum<Ability>(entry.Ability) != ability)
            {
                throw new InvalidDataException(
                    $"Ability {index + 1} must be {ability}.");
            }

            abilities[ability] = new(entry.Base, entry.Current);
        }

        var character = new Character(
            identity,
            abilities,
            BuildSpells(save.Spells))
        {
            Money = BuildMoney(save.Money),
            Status = ParseEnum<CreatureStatus>(save.Status),
            InPlay = save.InPlay,
            CurrentHitPoints = save.CurrentHitPoints,
            MaximumHitPoints = save.MaximumHitPoints,
            Progression = BuildProgression(save.Progression),
            Appearance = BuildAppearance(save.Appearance),
        };
        BuildRuntime(save.Runtime, character.Runtime);
        RequireCount(save.SavingThrows.Values, SavingThrowCount, "saving throws");
        for (var index = 0; index < SavingThrowCount; index++)
        {
            character.SavingThrows.Set(index, save.SavingThrows.Values[index]);
        }

        character.SavingThrows.Bonus = save.SavingThrows.Bonus;
        RequireCount(save.SpellSlots, SpellClassCount, "spell slot classes");
        for (var spellClass = 0; spellClass < SpellClassCount; spellClass++)
        {
            RequireCount(
                save.SpellSlots[spellClass],
                SpellLevelCount,
                "spell slot levels");
            for (var level = 1; level <= SpellLevelCount; level++)
            {
                character.SpellSlots.Set(
                    (byte)spellClass,
                    (byte)level,
                    save.SpellSlots[spellClass][level - 1]);
            }
        }

        for (var index = 0; index < save.Items.Count; index++)
        {
            character.AddItem(BuildItem(save.Items[index], itemIdFactory(index)));
        }

        foreach (var effect in save.Effects)
        {
            character.AddEffect(new ActiveEffect(
                KrynnMagicNames.Effect(effect.Id),
                effect.Duration,
                effect.Strength,
                effect.OnRemove));
        }

        return character;
    }

    private static KrynnSpellbookSave SaveSpells(SpellbookState spells) =>
        new(
            spells.SpellPreparation,
            Enumerable.Range(0, MemorizedSlotCount)
                .Where(slot => spells.Memorized[slot] is not null)
                .Select(slot => new KrynnMemorizedSpellSave(
                    slot,
                    KrynnMagicNames.Name(spells.Memorized[slot]!.Spell),
                    spells.Memorized[slot]!.Pending))
                .ToArray(),
            Enumerable.Range(0, KnownSpellCount)
                .Where(index => spells.Known[index])
                .Select(index => KrynnMagicNames.Name(SpellId.FromChampions((byte)(index + 1))))
                .ToArray());

    private static SpellbookState BuildSpells(KrynnSpellbookSave save)
    {
        var spells = new SpellbookState
        {
            SpellPreparation = save.SpellPreparation,
        };
        foreach (var memorized in save.Memorized)
        {
            if (KrynnMagicNames.Spell(memorized.Spell).Kind == SpellKind.None)
            {
                throw new InvalidDataException(
                    "A memorized spell needs a spell id.");
            }

            spells.SetMemorized(
                memorized.Slot,
                KrynnMagicNames.Spell(memorized.Spell),
                memorized.Pending);
        }

        foreach (var spell in save.Known)
        {
            spells.SetKnown(KrynnMagicNames.Spell(spell), true);
        }

        return spells;
    }

    private static Money BuildMoney(KrynnMoneySave save)
    {
        // The coin words are Pascal Words, as the record kept them.
        foreach (var value in new[]
        {
            save.Silver, save.Copper, save.Bronze, save.Platinum,
            save.Steel, save.Gems, save.Jewelry,
        })
        {
            if (value is < 0 or > ushort.MaxValue)
            {
                throw new InvalidDataException(
                    "A coin count must be between 0 and 65535.");
            }
        }

        return new(
            save.Silver,
            save.Copper,
            save.Bronze,
            save.Platinum,
            save.Steel,
            save.Gems,
            save.Jewelry);
    }

    private static KrynnProgressionSave SaveProgression(
        CharacterProgression progression) =>
        new(
            progression.ExceptionalStrength,
            progression.BaseExceptionalStrength,
            progression.LevelBucket,
            progression.BaseThac0,
            progression.HighestLevel,
            progression.DualClassThreshold,
            progression.DrainedLevels,
            progression.DrainedHitPoints,
            progression.MovementBase,
            progression.BaseArmorClass,
            progression.UsesStrength,
            progression.RolledHitPoints,
            progression.Experience,
            progression.ExperienceAward,
            progression.ExperienceBonusPerHitPoint,
            progression.ClassLevels.ToArray(),
            progression.EarlierClassLevels.ToArray());

    private static CharacterProgression BuildProgression(
        KrynnProgressionSave save)
    {
        var progression = new CharacterProgression
        {
            ExceptionalStrength = save.ExceptionalStrength,
            BaseExceptionalStrength = save.BaseExceptionalStrength,
            LevelBucket = save.LevelBucket,
            BaseThac0 = save.BaseThac0,
            HighestLevel = save.HighestLevel,
            DualClassThreshold = save.DualClassThreshold,
            DrainedLevels = save.DrainedLevels,
            DrainedHitPoints = save.DrainedHitPoints,
            MovementBase = save.MovementBase,
            BaseArmorClass = save.BaseArmorClass,
            UsesStrength = save.UsesStrength,
            RolledHitPoints = save.RolledHitPoints,
            Experience = save.Experience,
            ExperienceAward = save.ExperienceAward,
            ExperienceBonusPerHitPoint = save.ExperienceBonusPerHitPoint,
        };
        RequireCount(save.ClassLevels, ClassLevelCount, "class levels");
        RequireCount(save.EarlierClassLevels, ClassLevelCount, "earlier class levels");
        for (var index = 0; index < ClassLevelCount; index++)
        {
            progression.SetClassLevel(index, save.ClassLevels[index]);
            progression.SetEarlierClassLevel(index, save.EarlierClassLevels[index]);
        }

        return progression;
    }

    private static CharacterAppearance BuildAppearance(KrynnAppearanceSave save)
    {
        var appearance = new CharacterAppearance
        {
            // Saves made before 2026-12-21 hold 0 for characters the port
            // created; the source gives them 1 (chargen.pas:305).
            IconDimensions = save.IconDimensions == 0
                ? (byte)1
                : save.IconDimensions,
            IconHead = save.IconHead,
            IconBody = save.IconBody,
            IconSize = save.IconSize,
            PartyOrder = save.PartyOrder,
        };
        RequireCount(save.IconColors, IconColorCount, "icon colors");
        for (var index = 0; index < IconColorCount; index++)
        {
            appearance.SetIconColor(index, save.IconColors[index]);
        }

        return appearance;
    }

    private static KrynnRuntimeSave SaveRuntime(CharacterRuntimeState state) =>
        new(
            state.LevelUndead,
            state.AttackLevel,
            state.Modified,
            state.Attacks ?? 0,
            state.SecondaryAttacks,
            Enumerable.Range(0, CombatProfileCount)
                .Select(index => new KrynnUnarmedProfileSave(
                    state.UnarmedRolls[index],
                    state.UnarmedDice[index],
                    state.UnarmedModifiers[index]))
                .ToArray(),
            Enumerable.Range(0, CombatProfileCount)
                .Select(index => new KrynnCurrentProfileSave(
                    state.CurrentAttacks[index],
                    state.CurrentRolls[index],
                    state.CurrentDice[index],
                    state.CurrentModifiers[index]))
                .ToArray(),
            state.ClassMask,
            state.HandsEquipped,
            state.SaveBonus,
            state.Encumbrance,
            state.MagicResistance,
            state.TargetFlags,
            state.ItemCount,
            state.Hostile,
            state.QuickFight,
            state.AdjustedThac0 ?? 0,
            state.FrontArmorClass ?? UnsetArmorClass,
            state.RearArmorClass ?? UnsetArmorClass,
            state.CurrentMovement ?? 0,
            state.ThiefSkills.ToArray());

    private static void BuildRuntime(
        KrynnRuntimeSave save,
        CharacterRuntimeState state)
    {
        state.LevelUndead = save.LevelUndead;
        state.AttackLevel = save.AttackLevel;
        state.Modified = save.Modified;
        state.Attacks = save.Attacks;
        state.SecondaryAttacks = save.SecondaryAttacks;
        RequireCount(save.Unarmed, CombatProfileCount, "unarmed profiles");
        RequireCount(save.Current, CombatProfileCount, "current profiles");
        for (var index = 0; index < CombatProfileCount; index++)
        {
            var unarmed = save.Unarmed[index];
            state.SetUnarmedProfile(
                index,
                unarmed.Rolls,
                unarmed.Dice,
                unarmed.Modifier);
            var current = save.Current[index];
            state.SetCurrentProfile(
                index,
                current.Attacks,
                current.Rolls,
                current.Dice,
                current.Modifier);
        }

        state.ClassMask = save.ClassMask;
        state.HandsEquipped = save.HandsEquipped;
        state.SaveBonus = save.SaveBonus;
        state.Encumbrance = save.Encumbrance;
        state.MagicResistance = save.MagicResistance;
        state.TargetFlags = save.TargetFlags;
        state.ItemCount = save.ItemCount;
        state.Hostile = save.Hostile;
        state.QuickFight = save.QuickFight;
        state.AdjustedThac0 = save.AdjustedThac0;
        state.FrontArmorClass = save.FrontArmorClass;
        state.RearArmorClass = save.RearArmorClass;
        state.CurrentMovement = save.CurrentMovement;
        RequireCount(save.ThiefSkills, ThiefSkillCount, "thief skills");
        for (var index = 0; index < ThiefSkillCount; index++)
        {
            state.SetThiefSkill(index, save.ThiefSkills[index]);
        }
    }

    private static KrynnItemSave SaveItem(Item item) =>
        new(
            item.Name,
            item.Type.Value,
            item.Plus,
            item.SaveBonus,
            item.Equipped,
            item.UnidentifiedMask,
            item.Cursed,
            item.Weight,
            item.Quantity,
            item.Value,
            item.FirstNameId,
            item.SecondNameId,
            item.ThirdNameId,
            item.Variant switch
            {
                StandardItemData standard => new(
                    new(standard.Charges, standard.Effect, standard.Special),
                    null),
                ScrollData scroll => new(
                    null,
                    [
                        new(KrynnMagicNames.Name(scroll.First.Spell), scroll.First.Pending),
                        new(KrynnMagicNames.Name(scroll.Second.Spell), scroll.Second.Pending),
                        new(KrynnMagicNames.Name(scroll.Third.Spell), scroll.Third.Pending),
                    ]),
                _ => throw new InvalidOperationException(
                    $"Unsupported item variant {item.Variant.GetType().Name}."),
            });

    private static Item BuildItem(KrynnItemSave save, ItemId id)
    {
        ItemVariant variant;
        if (save.Variant is { Standard: { } standard, Scroll: null })
        {
            variant = new StandardItemData(
                standard.Charges,
                standard.Effect,
                standard.Special);
        }
        else if (save.Variant is { Standard: null, Scroll: { } scroll })
        {
            RequireCount(scroll, 3, "scroll spells");
            variant = new ScrollData(
                new(KrynnMagicNames.Spell(scroll[0].Spell), scroll[0].Pending),
                new(KrynnMagicNames.Spell(scroll[1].Spell), scroll[1].Pending),
                new(KrynnMagicNames.Spell(scroll[2].Spell), scroll[2].Pending));
        }
        else
        {
            throw new InvalidDataException(
                "An item needs exactly one of a standard or a scroll variant.");
        }

        return new Item(
            id,
            save.Name,
            new ItemTypeId(save.Type),
            variant,
            save.FirstNameId,
            save.SecondNameId,
            save.ThirdNameId)
        {
            Plus = save.Plus,
            SaveBonus = save.SaveBonus,
            Equipped = save.Equipped,
            UnidentifiedMask = save.UnidentifiedMask,
            Cursed = save.Cursed,
            Weight = save.Weight,
            Quantity = save.Quantity,
            Value = save.Value,
        };
    }

    private static T ParseEnum<T>(string name)
        where T : struct, Enum
    {
        if (!Enum.TryParse<T>(name, ignoreCase: false, out var value) ||
            !Enum.IsDefined(value) ||
            !name.All(char.IsAsciiLetter))
        {
            throw new InvalidDataException(
                $"'{name}' is not a supported {typeof(T).Name}.");
        }

        return value;
    }

    private static void RequireCount<T>(
        IReadOnlyList<T>? values,
        int count,
        string what)
    {
        if (values is null || values.Count != count)
        {
            throw new InvalidDataException(
                $"The character needs exactly {count} {what}.");
        }
    }
}
