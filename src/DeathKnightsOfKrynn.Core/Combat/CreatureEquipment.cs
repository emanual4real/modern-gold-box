using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using Krynn.Core.Combat;
using Krynn.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>What readying and recalculating a creature's equipment needs from the rest of the game.</summary>
// FightAiServices answers CountTargets, ToggleItemEffect (the effect engine's), interfaceState and RecalcAttacksLeft.
// Unimplemented: CharHlp.PrintBottomLine and CharHlp.CombatPrintCreatureInfo (the screen's).
public interface ICreatureEquipmentHost
{
    /// <summary>CharHlp.CountTargets(creature, 1, False).</summary>
    int CountAdjacentTargets(RoundCreature creature);

    /// <summary>ViewChar.ToggleItemEffect(item, equipping): the effect of a magical item that is readied or put away.</summary>
    void ToggleItemEffect(RoundCreature creature, Item item, bool equipping);

    /// <summary>CharHlp.PrintBottomLine(message).</summary>
    void PrintBottomLine(string message);

    /// <summary>GDVars.interfaceState = C_Ifc.IN_COMBAT.</summary>
    bool InCombat { get; }

    /// <summary>CbtActs.RecalcAttacksLeft(creature).</summary>
    void RecalcAttacksLeft(RoundCreature creature);

    /// <summary>CharHlp.CombatPrintCreatureInfo(creature).</summary>
    void PrintCreatureInfo(RoundCreature creature);
}

/// <summary>
/// The equipment of one creature during one <see cref="WeaponAndArmorEquipper"/> run: the source's <c>equipped[]</c> and
/// <c>handsEquipped</c>, which only <c>RecalcStats</c> refreshes, and the readying of items
/// (viewchar.pas:ToggleReadyItem, 610-678). It changes the creature's character as the source changes its items.
/// </summary>
// The items keep their identity for the whole run: the equipper compares them by reference, as the source compares
// pointers, so the services hand out the items as they were when the run began and write the readied flags back to the
// creature's character as new items.
public sealed class CreatureEquipment : IEquipmentServices<Item>
{
    private const int ThiefClass = (int)CharacterClass.Thief;

    private readonly RoundCreature creature;
    private readonly BaseItemTable table;
    private readonly byte partyMoveModifier;
    private readonly ICreatureEquipmentHost host;
    private readonly Item[] items;
    private readonly bool[] readied;
    private readonly Item?[] cache = new Item?[EquippedSlots.Count];
    private byte handsEquipped;

    public CreatureEquipment(
        RoundCreature creature,
        BaseItemTable table,
        byte partyMoveModifier,
        ICreatureEquipmentHost host)
    {
        this.creature = creature;
        this.table = table;
        this.partyMoveModifier = partyMoveModifier;
        this.host = host;
        items = [.. creature.Character.Items];
        readied = [.. items.Select(item => item.Equipped)];
        handsEquipped = creature.Character.Combat.HandsEquipped;
        Refresh(creature.Character);
    }

    /// <summary>GDVars.equippedWeight as of the last <see cref="RecalcStats"/>.</summary>
    public ushort EquippedWeight { get; private set; }

    /// <summary>
    /// combatai.pas:EquipWeaponAndArmor: re-equips the creature with its best weapon and shield. The creature's
    /// character is replaced as the items are readied and the statistics recalculated.
    /// </summary>
    /// <param name="partyMoveModifier">zone1^.modPartyMove, for the movement RecalcStats works out.</param>
    // ToggleReadyItem takes GDVars.currentCharacter as the creature whose item it readies. combat.pas:251 sets that to the
    // creature whose turn it is, which is the one that calls this; here the creature is passed in.
    // The equipped[] cache starts from the creature's items as if RecalcStats had just run (see EquippedSlots); the
    // hands start from the stored count.
    public static ushort Equip(
        RoundCreature creature,
        BaseItemTable table,
        byte partyMoveModifier,
        ICreatureEquipmentHost host)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(host);
        var services = new CreatureEquipment(creature, table, partyMoveModifier, host);
        WeaponAndArmorEquipper.Equip(creature.Character, table, creature.Target?.Character, services);
        return services.EquippedWeight;
    }

    public Item? Equipped(int slot) => cache[slot];

    public byte HandsEquipped
    {
        get => handsEquipped;
        set
        {
            handsEquipped = value;
            creature.Character.Combat.HandsEquipped = value;
        }
    }

    public int CountAdjacentTargets() => host.CountAdjacentTargets(creature);

    public void RecalcAttacksLeft() => host.RecalcAttacksLeft(creature);

    public void PrintCreatureInfo() => host.PrintCreatureInfo(creature);

    /// <summary>charhlp.pas:RecalcStats, then the refresh of the equipped[] cache that it makes.</summary>
    public void RecalcStats()
    {
        EquippedWeight = CharacterStats.Recalculate(creature.Character, table, partyMoveModifier);
        handsEquipped = creature.Character.Combat.HandsEquipped;
        Refresh(creature.Character);
    }

    /// <summary>viewchar.pas:ToggleReadyItem (610-678).</summary>
    // SOURCE DEFECT: combatai.pas:700-703 can pass nil, which ToggleReadyItem dereferences (viewchar.pas:617). C# cannot
    // continue from a null, so a null item is ignored.
    public void ToggleReadyItem(Item? item)
    {
        if (item is null)
        {
            return;
        }

        // The item may be the one the run began with or the creature's own copy after an earlier toggle.
        var index = Array.FindIndex(items, other => ReferenceEquals(other, item));
        if (index < 0)
        {
            index = creature.Character.Items.ToList().FindIndex(other => ReferenceEquals(other, item));
        }

        if (index < 0)
        {
            throw new ArgumentException("The item does not belong to the creature.", nameof(item));
        }

        item = items[index];

        var hasSpecial = item.Special > 0x7F;
        if (readied[index])
        {
            if (item.Cursed)
            {
                host.PrintBottomLine(ReadyRules.CursedText);
                return;
            }

            readied[index] = false;
            Store();
            if (hasSpecial)
            {
                host.ToggleItemEffect(creature, item, false);
            }

            return;
        }

        var info = table[item.Type];
        var character = creature.Character;
        var (refusal, refusedSlot) = ReadyItemRules.Check(
            new(item.Type, info.Slot, info.Hands, info.ClassMask, item.UnidentifiedMask),
            new(
                handsEquipped,
                character.Identity.RobeOrder,
                character.Progression.ClassLevels[ThiefClass],
                character.Identity.Race == Race.Kender,
                character.Combat.ClassMask),
            slot => cache[slot] is not null);
        if (refusal == ReadyRefusal.None)
        {
            readied[index] = true;
            Store();
            if (hasSpecial)
            {
                host.ToggleItemEffect(creature, item, true);
            }
        }
        else if (refusal != ReadyRefusal.HandsFull || !host.InCombat || character.Combat.QuickFight == 0)
        {
            // viewchar.pas:668-669: the name of the item in the way is built again before it is printed (the stored name field is not
            // kept current); nothing in the way is a nil read it cannot survive.
            var occupant = cache[refusedSlot] is { } inTheWay ? ItemNames.Build(inTheWay, false, false) : string.Empty;
            host.PrintBottomLine(ReadyItemRules.Message(refusal, occupant));
        }
    }

    // Writes the readied flags into the creature's character, as the source sets item^.equipped.
    private void Store() =>
        creature.Character.Items = Rebuilt();

    private Item[] Rebuilt() =>
        [.. items.Select((item, index) => item.Equipped == readied[index] ? item : item.With(_w => { _w.Equipped = readied[index]; }))];

    // equipped[] as RecalcStats fills it, mapped back to the items the run started with.
    private void Refresh(DeathKnightsCharacter character)
    {
        var slots = DeathKnightsSlots.Of(character, table);
        for (var slot = 0; slot < cache.Length; slot++)
        {
            var found = slots[slot];
            cache[slot] = found is null
                ? null
                : items[Array.FindIndex([.. character.Items], other => ReferenceEquals(other, found))];
        }
    }
}
