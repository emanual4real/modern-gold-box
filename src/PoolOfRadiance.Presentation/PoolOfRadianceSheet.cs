using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// What the shared <see cref="CharacterSheetPanel"/> shows of a Pool of Radiance character (OVL19.PAS:83-330), with the
/// game's words (POOLVARS.PAS, RaceNames and the tables after it).
/// </summary>
// DECIDED (user, 2026-12-27): DKK's sheet layout, not PoR's.
public static class PoolOfRadianceSheet
{
    public static IReadOnlyList<string> RaceNames { get; } =
        ["Monster", "Dwarf", "Elf", "Gnome", "Half-Elf", "Halfling", "Half-Orc", "Human"];

    public static IReadOnlyList<string> ClassNames { get; } =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Magic-User", "Thief", "Monk", "Cleric/Fighter",
        "Cleric/Fighter/Magic-User", "Cleric/Ranger", "Cleric/Magic-User", "Cleric/Thief", "Fighter/Magic-User",
        "Fighter/Thief", "Fighter/Magic-User/Thief", "Magic-User/Thief"
    ];

    private static readonly string[] AbilityNames = ["STR", "INT", "WIS", "DEX", "CON", "CHA"];
    // POOLVARS.PAS:MoneyKindNames, in the order of CoinKind.
    internal static readonly string[] CoinNames = ["Copper", "Silver", "Electrum", "Gold", "Platinum", "Gems", "Jewelry"];

    /// <summary>Works the combat values out, as the game does before it draws them (OVL19.PAS:235), and makes the
    /// sheet's contents.</summary>
    public static CharacterSheetContents Contents(PoolCharacter character, BaseItemTable table, bool detectMagic = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        PoolCombatValues.Recalculate(character, table);
        var slots = PoolInventory.Slots(character, table);
        var combat = character.Combat;
        return new CharacterSheetContents
        {
            Member = character,
            NonPlayer = character.IsNonPlayer,
            Status = CharacterWords.Statuses[(int)character.Status],
            Gender = CharacterWords.Genders[(int)character.Sex],
            Age = character.Age,
            Alignment = CharacterWords.Alignments[(int)character.Alignment],
            Race = RaceNames[(int)character.Race],
            ClassLine = ClassNames[(int)character.Classes],
            Levels = string.Join('/', character.ClassLevels.Where(level => level > 0)),
            Experience = character.Experience,
            Abilities = [.. AbilityNames.Select((name, index) => Score(character, name, (Ability)index))],
            Money = [.. CoinNames.Select((name, kind) => new SheetMoney(name, character.Coins[kind]))],
            Encumbrance = PoolInventory.CarriedWeight(character),
            Thac0 = 60 - combat.ToHit,
            Movement = ShownMovement(character, combat.Movement),
            Damage = CharacterWords.Damage(combat.DamageRolls, combat.DamageSides, combat.DamageModifier),
            Weapon = Line(slots[0], detectMagic),
            Armor = Line(slots[2], detectMagic)
        };
    }

    private static string? Line(Item? item, bool detectMagic) =>
        item is null ? null : PoolItemNames.Build(item, readiedColumn: false, detectMagic);

    // OVL19.PAS:255-259: Haste (effect $2A) doubles the movement shown, then Slow ($27) halves it.
    private static int ShownMovement(PoolCharacter character, int movement)
    {
        const byte doubling = (byte)EffectKind.Slowed, halving = (byte)EffectKind.Hasted;
        if (character.Effects.Any(effect => effect.Id == doubling))
        {
            movement *= 2;
        }
        return character.Effects.Any(effect => effect.Id == halving) ? movement / 2 : movement;
    }

    // OVL19.PAS:267-305.
    private static SheetAbility Score(PoolCharacter character, string name, Ability ability)
    {
        var score = character.Score(ability);
        var percentile = ability == Ability.Strength && score == 18 && character.ExceptionalStrength > 0
            ? CharacterWords.ExceptionalStrength(character.ExceptionalStrength)
            : null;
        return new SheetAbility(name, score, percentile, Changed: false);
    }
}
