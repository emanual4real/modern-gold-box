using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterRuntimeState
{
    private readonly byte[] thiefSkills = new byte[8];
    private readonly byte[] unarmedRolls = new byte[2];
    private readonly byte[] unarmedDice = new byte[2];
    private readonly sbyte[] unarmedModifiers = new sbyte[2];
    private readonly byte[] currentAttacks = new byte[2];
    private readonly byte[] currentRolls = new byte[2];
    private readonly byte[] currentDice = new byte[2];
    private readonly sbyte[] currentModifiers = new sbyte[2];
    private readonly Item?[] equipped = new Item?[13];

    public sbyte LevelUndead { get; set; }
    public byte AttackLevel { get; set; }
    public byte Modified { get; set; }
    public byte? Attacks { get; set; }
    public byte SecondaryAttacks { get; set; }
    public byte HandsEquipped { get; set; }
    public sbyte SaveBonus { get; set; }
    public byte Morale { get; set; }
    public ushort Encumbrance { get; set; }
    public byte MagicResistance { get; set; }
    public byte TargetFlags { get; set; }
    public byte ItemCount { get; set; }
    public byte ClassMask { get; set; }
    public sbyte Hostile { get; set; }
    public byte QuickFight { get; set; }
    public int AttackRollPenaltyAdjustment { get; set; }
    public int AttackRollScratchAdjustment { get; set; }
    public int SavingThrowScratchAdjustment { get; set; }
    public void AddRollBonus()
    {
        AttackRollScratchAdjustment++;
        SavingThrowScratchAdjustment++;
    }
    public byte PendingEffectId { get; set; }
    public byte? AdjustedThac0 { get; set; }
    public int? FrontArmorClass { get; set; }
    public int? RearArmorClass { get; set; }
    public byte? CurrentMovement { get; set; }
    public IReadOnlyList<byte> ThiefSkills => thiefSkills;
    public IReadOnlyList<byte> UnarmedRolls => unarmedRolls;
    public IReadOnlyList<byte> UnarmedDice => unarmedDice;
    public IReadOnlyList<sbyte> UnarmedModifiers => unarmedModifiers;
    public IReadOnlyList<byte> CurrentAttacks => currentAttacks;
    public IReadOnlyList<byte> CurrentRolls => currentRolls;
    public IReadOnlyList<byte> CurrentDice => currentDice;
    public IReadOnlyList<sbyte> CurrentModifiers => currentModifiers;
    public IReadOnlyList<Item?> Equipped => equipped;

    public void ClearEquipped()
    {
        Array.Clear(equipped);
    }

    public void SetEquipped(int slot, Item? item)
    {
        if (slot is < 0 or >= 13)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        equipped[slot] = item;
    }

    public byte GetThiefSkill(int index)
    {
        EnsureThiefSkillIndex(index);
        return thiefSkills[index];
    }

    public void SetThiefSkill(int index, byte value)
    {
        EnsureThiefSkillIndex(index);
        thiefSkills[index] = value;
    }

    public void SetUnarmedProfile(
        int index,
        byte rolls,
        byte dice,
        sbyte modifier)
    {
        EnsureCombatIndex(index);
        unarmedRolls[index] = rolls;
        unarmedDice[index] = dice;
        unarmedModifiers[index] = modifier;
    }

    public void SetCurrentProfile(
        int index,
        byte attacks,
        byte rolls,
        byte dice,
        sbyte modifier)
    {
        EnsureCombatIndex(index);
        currentAttacks[index] = attacks;
        currentRolls[index] = rolls;
        currentDice[index] = dice;
        currentModifiers[index] = modifier;
    }

    private static void EnsureThiefSkillIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= 8)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    private static void EnsureCombatIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= 2)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }
}
