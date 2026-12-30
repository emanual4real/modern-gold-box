using ModernGoldBox.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>CoK's equipment for <see cref="WeaponAndArmorRules"/> (combatai.pas:750-896).</summary>
public sealed class ChampionsEquipmentServices : IEquipmentServices<Item>
{
    private readonly Character character;
    private readonly BaseItemCatalog baseItems;
    private readonly EquipmentRecalculationService recalculation;
    private readonly EquipmentCommand equipment;
    private readonly Func<int> countAdjacentTargets;
    private readonly Action recalcAttacksLeft;

    private ChampionsEquipmentServices(
        Character character,
        BaseItemCatalog baseItems,
        Func<int> countAdjacentTargets,
        Action recalcAttacksLeft)
    {
        this.character = character;
        this.baseItems = baseItems;
        this.countAdjacentTargets = countAdjacentTargets;
        this.recalcAttacksLeft = recalcAttacksLeft;
        recalculation = new(baseItems);
        equipment = new(baseItems);
    }

    /// <summary>Re-equips the creature with its best weapon and shield.</summary>
    public static void EquipWeaponAndArmor(
        CombatantState combatant,
        BaseItemCatalog baseItems,
        Func<int> countAdjacentTargets,
        Action recalcAttacksLeft)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(baseItems);
        ArgumentNullException.ThrowIfNull(countAdjacentTargets);
        ArgumentNullException.ThrowIfNull(recalcAttacksLeft);
        var character = combatant.Character;
        var runtime = character.Runtime;
        // combatai.pas:781-783 unarmed*[1]: Pascal phase 1 is runtime index 0.
        var wielder = new ArmingWielder(
            runtime.ClassMask,
            unchecked((byte)character.Identity.Alignment),
            runtime.UnarmedRolls[0],
            runtime.UnarmedDice[0],
            runtime.UnarmedModifiers[0],
            HolyWaterType: 54);
        WeaponAndArmorRules.Equip(
            wielder,
            [.. character.Inventory],
            item => Describe(baseItems, item),
            combatant.Target is CombatantState { UndeadLevel: > 0 },
            new ChampionsEquipmentServices(character, baseItems, countAdjacentTargets, recalcAttacksLeft));
    }

    /// <summary>An item as the rule reads it.</summary>
    // A scroll keeps its spells where another item keeps its effect and special; no scroll is a weapon or a shield.
    public static ArmingItem Describe(BaseItemCatalog baseItems, Item item)
    {
        ArgumentNullException.ThrowIfNull(baseItems);
        ArgumentNullException.ThrowIfNull(item);
        var info = baseItems.Require(item.Type);
        var standard = item.Variant as StandardItemData;
        return new(
            (byte)item.Type.Value,
            info.Slot,
            info.Hands,
            info.ClassMask,
            info.Properties,
            info.Range,
            info.RateOfFire,
            info.SmallDamageRolls,
            info.SmallDamageDice,
            info.SmallDamageModifier,
            item.Plus,
            item.Cursed,
            standard?.Effect ?? 0,
            standard?.Special ?? 0);
    }

    public byte HandsEquipped
    {
        get => character.Runtime.HandsEquipped;
        set => character.Runtime.HandsEquipped = value;
    }

    public Item? Equipped(int slot) => character.Runtime.Equipped[slot];

    public int CountAdjacentTargets() => countAdjacentTargets();

    // viewchar.pas:613-675. Checked against the stored hands and slots (storedState), so a special item's effect is toggled
    // and a refused ready (a non-kender's hoopak, hands full) leaves the item off. In a fight the character's removal hook
    // runs the item effect's handler (fxengine.pas:286-287).
    // SOURCE DEFECT: (combatai.pas:879) with no pick the source dereferences nil; C# cannot, so nothing is toggled.
    // Unimplemented: ToggleReadyItem's refusal messages (viewchar.pas:665-674); err 3 prints only for a player-controlled
    // creature in combat.
    public void ToggleReadyItem(Item? item)
    {
        if (item is not null)
        {
            equipment.Toggle(character, item, storedState: true);
        }
    }

    public void RecalcStats() => recalculation.Recalculate(character);

    public void RecalcAttacksLeft() => recalcAttacksLeft();

    // CombatPrintCreatureInfo (combatai.pas:895) is the screen's, which draws the creature from its state.
    public void PrintCreatureInfo()
    {
    }
}
