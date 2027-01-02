using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Knights;
using Krynn.Core.Deities;
using Krynn.Core.SavingThrows;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterDerivedStatCalculator
{
    private readonly ThiefSkillCalculator thiefSkills = new();
    private readonly ItemClassMaskCatalog? itemClassMasks;

    public CharacterDerivedStatCalculator(
        ItemClassMaskCatalog? itemClassMasks = null)
    {
        this.itemClassMasks = itemClassMasks;
    }

    // The table is shared with Death Knights of Krynn (Krynn.Core.Characters.KrynnClassTables); this game reads levels 0 to 12.
    private static readonly byte[] ClassMasks = [.. KrynnNames.ClassMaskBits];

    public void Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var progression = character.Progression;
        foreach (var level in progression.ClassLevels)
        {
            if (level > 12)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(character),
                    level,
                    "Current class level must be between 0 and 12.");
            }
        }

        var stats = ClassRecalculation.Calculate(
            progression.ClassLevels,
            character.Identity.Deity,
            character.Identity.Race);
        progression.BaseThac0 = stats.Thac0;
        progression.HighestLevel = stats.HighestLevel;
        character.Runtime.ClassMask = stats.ClassMask;
        if (stats.AttackRate is { } attacks)
        {
            character.Runtime.Attacks = attacks;
        }

        RecalculateSpellSlots(character);
        RecalculateSaves(character);

        // DECIDED (user decision 2026-12-23): classcal.pas:209-229 also applies the earlier classes' THAC0, attacks, class mask and saving throws; there are none.
        if (progression.ClassLevels[(int)CharacterClass.Thief] > 0)
        {
            thiefSkills.Recalculate(character);
        }

        if (itemClassMasks is not null)
        {
            foreach (var item in character.Inventory.Where(
                item => item.Equipped && !item.Cursed))
            {
                var itemMask = itemClassMasks.Require(item.Type);
                if ((itemMask & character.Runtime.ClassMask) == 0)
                {
                    item.Equipped = false;
                }
            }
        }

        RecalculateLevelBucket(character);
    }

    public static void RecalculateLevelBucket(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var progression = character.Progression;
        // DECIDED (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        var combined = progression.ClassLevels[(int)CharacterClass.Knight] - 1;
        var bucket = checked((byte)((combined / 5) + 1));
        progression.LevelBucket = bucket;
    }

    /// <summary>
    /// classcal.pas:84-170 RecalcSpellSlots. Clears every slot, then walks
    /// the class levels in class order: cleric, knight, ranger and mage add
    /// slots and known spells; every equipped item with special $81 then
    /// doubles the magic-user slots of spell levels 1 to 3.
    /// </summary>
    public static void RecalculateSpellSlots(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        var (slots, learnsClericSpells) = ClassRecalculation.SpellSlots(
            character.Progression.ClassLevels,
            character.Identity.Deity,
            character.Identity.KnightOrder,
            (byte)character.Identity.RobeOrder,
            character.Abilities[Ability.Wisdom].Current,
            lastGainLevel: 8,
            rangerGains: false);
        for (byte spellClass = 0; spellClass < 4; spellClass++)
        {
            for (byte spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                character.SpellSlots.Set(spellClass, spellLevel, slots[spellClass, spellLevel]);
            }
        }

        if (learnsClericSpells)
        {
            AddClericKnownSpells(character);
        }

        if (character.Progression.ClassLevels[(int)CharacterClass.Ranger] > 7)
        {
            AddDruidKnownSpells(character);
        }

        // classcal.pas:162-168: every equipped item whose special byte is $81
        // doubles magic-user slots 1-3, once per such item. The source reads
        // the special byte without checking the item type, so a scroll's
        // third spell byte counts too (EquipmentItemEffect.ReadSpecial).
        foreach (var item in character.Inventory)
        {
            if (!item.Equipped ||
                Items.EquipmentItemEffect.ReadSpecial(item) != 0x81)
            {
                continue;
            }

            for (byte spellLevel = 1; spellLevel <= 3; spellLevel++)
            {
                // classcal.pas:166: Inc on a Byte wraps ({$R-}).
                character.SpellSlots.Set(
                    3,
                    spellLevel,
                    unchecked((byte)(
                        character.SpellSlots.Get(3, spellLevel) * 2)));
            }
        }
    }

    // classcal.pas:148-150: a ranger above level 7 knows every druid spell of ids 1 to 100.
    private static void AddDruidKnownSpells(Character character)
    {
        foreach (var definition in Magic.KnownSpellDefinitions.All)
        {
            if (definition.Id.ChampionsNumber is >= 1 and <= 100 &&
                definition.CastClass == 1)
            {
                character.Spells.SetKnown(definition.Id, true);
            }
        }
    }

    // gdconsts.pas:1103-1106 knownSpellTable[1]: the cleric list per spell
    // level, each read up to its first 0 (classcal.pas:110-116, 128-134).
    private static readonly byte[][] ClericKnownSpells =
    [
        [1, 3, 5, 6, 8],
        [22, 23, 24, 25, 26, 27, 28],
        [37, 39, 41, 42, 43],
        [67, 70, 58, 69],
    ];

    /// <summary>
    /// classcal.pas:108-117 and 126-135: for each spell level 1-4 with
    /// cleric slots, every spell of knownSpellTable[1] at that level becomes
    /// known. Known spells are only added, never cleared.
    /// </summary>
    private static void AddClericKnownSpells(Character character)
    {
        for (var index = 0; index < ClericKnownSpells.Length; index++)
        {
            if (character.SpellSlots.Get(0, (byte)(index + 1)) == 0)
            {
                continue;
            }

            foreach (var spell in ClericKnownSpells[index])
            {
                character.Spells.SetKnown(SpellId.FromChampions(spell), true);
            }
        }
    }

    private static void RecalculateSaves(Character character)
    {
        var hasBonusItem = character.Inventory.Any(item =>
            item.Equipped &&
            item.Variant is StandardItemData standard &&
            standard.Special > 0x80 &&
            (standard.Special & 0x7F) == 6);
        // DECIDED (user, 2026-12-23): dual classing is removed, so the source's extra step for the last class's earlier level
        // (classcal.pas:283-286) is left out, as in Death Knights of Krynn. In the source it gives a Knight a read of level 0,
        // outside the table.
        var saves = ClassSavingThrows.Calculate(
            // DECIDED (user, 2026-12-26): Paladins save as in Death Knights of Krynn, with the Fighter's numbers. The source's
            // Paladin rows are 2 better (gdconsts.pas:1086-1088), but this game's character creation makes no Paladins.
            KrynnClassTables.SavingThrows,
            character.Progression.ClassLevels,
            character.Identity.Race,
            character.Abilities[Ability.Constitution].Current,
            hasBonusItem);
        for (byte save = 0; save < ClassSavingThrows.Count; save++)
        {
            character.SavingThrows.Set(save, saves[save]);
        }
    }
}
