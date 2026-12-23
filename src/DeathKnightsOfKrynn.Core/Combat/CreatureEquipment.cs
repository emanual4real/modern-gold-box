using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>What readying and recalculating a creature's equipment needs from the rest of the game.</summary>
// Unimplemented: every member. They are CharHlp.CountTargets (charhlp.pas:1386-1412), ViewChar.ToggleItemEffect
// (viewchar.pas:569-608, which calls the effects engine), CharHlp.PrintBottomLine, GDVars.interfaceState,
// CbtActs.RecalcAttacksLeft (ported as AttackRates, which needs the round number and the effects) and
// CharHlp.CombatPrintCreatureInfo.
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
public sealed class CreatureEquipment : IEquipmentServices
{
    private const int ThiefClass = (int)CharacterClass.Thief;
    private const byte LeatherRobe = 39;
    private const byte Hoopak = 67;
    private const byte Arrows = 30;
    private const byte Quarrels = 12;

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
    // PORT DEFECT: ToggleReadyItem takes GDVars.currentCharacter as the creature whose item it readies. combat.pas:251
    // sets that to the creature whose turn it is, which is the one that calls this; the port uses the creature it is given.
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
            creature.Character = creature.Character with
            {
                Combat = creature.Character.Combat with { HandsEquipped = value },
            };
        }
    }

    public int CountAdjacentTargets() => host.CountAdjacentTargets(creature);

    public void RecalcAttacksLeft() => host.RecalcAttacksLeft(creature);

    public void PrintCreatureInfo() => host.PrintCreatureInfo(creature);

    /// <summary>charhlp.pas:RecalcStats, then the refresh of the equipped[] cache that it makes.</summary>
    public void RecalcStats()
    {
        var result = CharacterStats.Recalculate(creature.Character, table, partyMoveModifier);
        creature.Character = result.Character;
        EquippedWeight = result.EquippedWeight;
        handsEquipped = result.Character.Combat.HandsEquipped;
        Refresh(result.Character);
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
                host.PrintBottomLine("It's Cursed");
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
        var error = 0;
        var errorSlot = (int)info.Slot;
        if (handsEquipped + info.Hands > 2)
        {
            error = 3;
        }

        if (info.Slot <= 8)
        {
            if (cache[info.Slot] is not null)
            {
                error = 2;
            }
        }
        else if (info.Slot == 9 && cache[10] is not null)
        {
            error = 2;
        }

        if (item.Type == LeatherRobe)
        {
            var order = character.Identity.RobeOrder;
            var allowed = (order == 1 && (item.UnidentifiedMask & 0x20) != 0) ||
                (order == 2 && (item.UnidentifiedMask & 0x10) != 0);
            var thief = character.Progression.ClassLevels[ThiefClass];
            if (!allowed && thief <= 9)
            {
                error = thief > 0 ? 6 : 4;
            }
        }

        if (item.Type == Hoopak && character.Identity.Race != Race.Kender)
        {
            error = 5;
        }

        if (item.Type == Arrows && cache[11] is not null)
        {
            error = 2;
            errorSlot = 11;
        }

        if (item.Type == Quarrels && cache[12] is not null)
        {
            error = 2;
            errorSlot = 12;
        }

        if ((info.ClassMask & character.Combat.ClassMask) == 0)
        {
            error = 1;
        }

        switch (error)
        {
            case 0:
                readied[index] = true;
                Store();
                if (hasSpecial)
                {
                    host.ToggleItemEffect(creature, item, true);
                }

                break;
            case 1:
                host.PrintBottomLine("Wrong Class");
                break;
            case 2:
                // The source prints the name of the item in the way; nothing in the way is a nil read it cannot survive.
                host.PrintBottomLine("already using " + (cache[errorSlot]?.Name ?? string.Empty));
                break;
            case 3:
                if (!host.InCombat || character.Combat.QuickFight == 0)
                {
                    host.PrintBottomLine("Your hands are full!");
                }

                break;
            case 4:
                host.PrintBottomLine("Wrong Magical Order");
                break;
            case 5:
                host.PrintBottomLine("Usable Only By Kender");
                break;
            case 6:
                host.PrintBottomLine("Thief Level Too Low");
                break;
        }
    }

    // Writes the readied flags into the creature's character, as the source sets item^.equipped.
    private void Store() =>
        creature.Character = creature.Character with { Items = Rebuilt() };

    private Item[] Rebuilt() =>
        [.. items.Select((item, index) => item.Equipped == readied[index] ? item : item with { Equipped = readied[index] })];

    // equipped[] as RecalcStats fills it, mapped back to the items the run started with.
    private void Refresh(DeathKnightsCharacter character)
    {
        var slots = EquippedSlots.Of(character, table);
        for (var slot = 0; slot < cache.Length; slot++)
        {
            var found = slots[slot];
            cache[slot] = found is null
                ? null
                : items[Array.FindIndex([.. character.Items], other => ReferenceEquals(other, found))];
        }
    }
}
