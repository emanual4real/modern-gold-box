using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed class CharacterSheetBuilder
{
    private static readonly string[] Classes =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Mage",
        "Thief", "Knight", "Cleric/Fighter", "Cleric/Fighter/Mage",
        "Cleric/Ranger", "Cleric/Mage", "Cleric/Thief",
        "Fighter/Mage", "Fighter/Thief", "Fighter/Mage/Thief",
        "Mage/Thief",
    ];
    private static readonly string[] Races =
    [
        "Silvanesti Elf", "Qualinesti Elf", "Half-elf",
        "Mountain Dwarf", "Hill Dwarf", "Kender", "Human", "Monster",
    ];
    private static readonly string[] Alignments =
    [
        "Lawful Good", "Lawful Neutral", "Lawful Evil", "Neutral Good",
        "True Neutral", "Neutral Evil", "Chaotic Good",
        "Chaotic Neutral", "Chaotic Evil",
    ];
    private static readonly string[] Deities =
    [
        "None", "Paladine", "Majere", "Kiri-Jolith", "Mishakal",
        "Sirrion", "Reorx", "Shinare",
    ];
    private static readonly string[] RobeOrders =
        ["", "White", "Red", "Black"];
    private static readonly string[] Statuses =
    [
        "Okay", "Animated", "tempgone", "Running", "Unconscious",
        "Dying", "Dead", "Stoned", "Gone",
    ];

    public CharacterSheetView Build(
        Character character,
        BaseItemCatalog? baseItems = null,
        bool detectMagic = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (baseItems is not null)
        {
            new EquipmentRecalculationService(baseItems)
                .Recalculate(character);
        }

        var abilities = Enum.GetValues<Ability>()
            .Select(ability =>
            {
                var score = character.Abilities[ability];
                var exceptionalModified =
                    ability == Ability.Strength &&
                    character.Progression.ExceptionalStrength !=
                    character.Progression.BaseExceptionalStrength;
                return (
                    Ability: ability,
                    Current: (int)score.Current,
                    Modified: score.Current != score.Base,
                    ExceptionalStrength:
                        character.Progression.ExceptionalStrength,
                    ExceptionalStrengthText:
                        FormatExceptionalStrength(
                            character.Progression.ExceptionalStrength),
                    ModifiedExceptionalStrength: exceptionalModified);
            })
            .ToArray();
        var money = Enum.GetValues<CoinType>()
            .Where(type => (byte)type != 0 && character.Money[type] > 0)
            .Select(type => (type, character.Money[type]))
            .ToArray();
        var movement =
            (int)(character.Runtime.CurrentMovement ??
                  character.Progression.MovementBase);
        if (character.HasEffect(KnownEffectIds.Hasted))
        {
            movement *= 2;
        }
        if (character.HasEffect(KnownEffectIds.Slowed))
        {
            movement /= 2;
        }

        return new(
            character.Identity.Name,
            Name(Statuses, (int)character.Status, character.Status.ToString()),
            Name(
                ["Male", "Female"],
                character.Identity.Gender,
                character.Identity.Gender.ToString()),
            character.Identity.Age,
            Name(
                Alignments,
                character.Identity.Alignment,
                character.Identity.Alignment.ToString()),
            Name(Races, (int)character.Identity.Race, character.Identity.Race.ToString()),
            FormatClass(character),
            FormatLevels(character),
            character.Progression.Experience,
            abilities,
            money,
            character.CurrentHitPoints,
            character.MaximumHitPoints,
            character.Runtime.FrontArmorClass ??
                character.Progression.BaseArmorClass,
            character.Runtime.Encumbrance,
            60 - (
                character.Runtime.AdjustedThac0 ??
                character.Progression.BaseThac0),
            movement,
            FormatDamage(character),
            // viewchar.pas:208-211: both lines go through
            // charhlp.pas:PrintItemString, which builds the name from
            // the item's name parts.
            FormatEquipped(character.Runtime.Equipped[0], detectMagic),
            FormatEquipped(character.Runtime.Equipped[2], detectMagic))
        {
            NameColor = CreatureNameColor.For(character),
        };
    }

    public static string RightAlign(
        string value,
        int width)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        return value.PadLeft(width);
    }

    private static string? FormatEquipped(Item? item, bool detectMagic) =>
        item is null
            ? null
            : CharacterViewSession.ItemText(
                item,
                inventoryView: false,
                detectMagic);

    private static string FormatClass(Character character)
    {
        var result = Name(
            Classes,
            (int)character.Identity.CharacterClass,
            character.Identity.CharacterClass.ToString());
        if (character.Progression.ClassLevels[0] > 0)
        {
            result =
                $"{Name(Deities, character.Identity.Deity, character.Identity.Deity.ToString())} {result}";
        }
        if (character.Progression.ClassLevels[5] > 0)
        {
            var order = Name(
                RobeOrders,
                character.Identity.RobeOrder,
                string.Empty);
            var mage = result.IndexOf("Mage", StringComparison.Ordinal);
            if (mage >= 0 && order.Length > 0)
            {
                result = result.Insert(mage, $"{order} ");
            }
        }
        if (character.Progression.ClassLevels[7] > 0)
        {
            result += character.Identity.KnightOrder switch
            {
                1 => " of the Crown",
                2 => " of the Sword",
                3 => " of the Rose",
                _ => string.Empty,
            };
        }
        return result;
    }

    private static string FormatLevels(Character character)
    {
        var levels = new List<int>();
        for (var index = 0; index < 8; index++)
        {
            var level = character.Progression.ClassLevels[index];
            var earlier = character.Progression.EarlierClassLevels[index];
            if (level > 0 ||
                earlier > 0 &&
                earlier < character.Progression.CurrentDualClassLevel)
            {
                levels.Add(level + earlier);
            }
        }
        return string.Join('/', levels);
    }

    private static string FormatDamage(Character character)
    {
        // viewchar.pas:282-286 curRolls/curDice/curMod[1]: Pascal phase 1
        // is runtime index 0.
        var rolls = character.Runtime.CurrentRolls[0];
        var dice = character.Runtime.CurrentDice[0];
        var modifier = character.Runtime.CurrentModifiers[0];
        return modifier switch
        {
            > 0 => $"{rolls}d{dice}+{modifier}",
            < 0 => $"{rolls}d{dice}-{Math.Abs(modifier)}",
            _ => $"{rolls}d{dice}",
        };
    }

    private static string FormatExceptionalStrength(byte value) =>
        value == 100
            ? "00"
            : value.ToString("D2");

    private static string Name(
        IReadOnlyList<string> names,
        int index,
        string fallback) =>
        index >= 0 && index < names.Count
            ? names[index]
            : fallback;
}
