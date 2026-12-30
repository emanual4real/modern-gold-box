using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Combat;

/// <summary>
/// The computer's choice of weapon and shield (OVL09.PAS, ScoreItem and UseBestItem) on the shared
/// <see cref="WeaponAndArmorRules"/>.
/// </summary>
internal sealed class PoolArming : IEquipmentServices<Item>
{
    // OVL09.PAS, ScoreItem: the item kind that scores 8 against an undead target.
    private const byte HolyWater = 0x55;

    private readonly PoolCharacter character;
    private readonly BaseItemTable table;
    private readonly Func<int> countAdjacentTargets;
    private readonly Action recalcAttacks;

    private readonly Action<Item, bool> readied;

    private PoolArming(
        PoolCharacter character, BaseItemTable table, Func<int> countAdjacentTargets, Action recalcAttacks,
        Action<Item, bool> readied)
    {
        this.readied = readied;
        this.character = character;
        this.table = table;
        this.countAdjacentTargets = countAdjacentTargets;
        this.recalcAttacks = recalcAttacks;
        HandsEquipped = PoolInventory.Slots(character, table).HandsEquipped;
    }

    /// <param name="readied">Told of each item readied, or put away (true), for its effect.</param>
    public static void Arm(
        PoolCreature creature, BaseItemTable table, Func<int> countAdjacentTargets, Action recalcAttacks,
        Action<Item, bool> readied)
    {
        var character = (PoolCharacter)creature.Character;
        var wielder = new ArmingWielder(
            character.UsableItemBits, unchecked((byte)character.Alignment), character.BaseDamageRolls,
            character.BaseDamageSides, character.BaseDamageModifier, HolyWater);
        WeaponAndArmorRules.Equip(
            wielder, [.. character.Items], item => ArmingItem.Of(table, item),
            creature.Target?.Character is PoolCharacter { UndeadRank: > 0 },
            new PoolArming(character, table, countAdjacentTargets, recalcAttacks, readied));
    }

    public Item? Equipped(int slot) => PoolInventory.Slots(character, table)[slot];

    public byte HandsEquipped { get; set; }

    public int CountAdjacentTargets() => countAdjacentTargets();

    // OVL19.PAS:547-630, ReadyItem: a readied item is put away unless cursed; another is readied if there is room.
    public void ToggleReadyItem(Item? item)
    {
        if (item is null)
        {
            return;
        }

        if (item.Equipped)
        {
            item.Equipped = item.Cursed;
            if (!item.Equipped)
            {
                readied(item, true);
            }

            return;
        }

        var slots = PoolInventory.Slots(character, table);
        var info = table[item.Type];
        var (failure, _) = ReadyRules.Check(
            item.Type, info.Slot, info.Hands, info.ClassMask, HandsEquipped, character.UsableItemBits,
            taken => slots[taken] is not null, PoolInventory.Arrows, PoolInventory.Quarrels);
        item.Equipped = failure == ReadyFailure.None;
        if (item.Equipped)
        {
            readied(item, false);
        }
    }

    public void RecalcStats()
    {
        PoolCombatValues.Recalculate(character, table);
        HandsEquipped = PoolInventory.Slots(character, table).HandsEquipped;
    }

    public void RecalcAttacksLeft() => recalcAttacks();

    public void PrintCreatureInfo()
    {
    }
}
