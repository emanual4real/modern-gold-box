namespace ModernGoldBox.Core.Items;

/// <summary>
/// What a character's readied items and Dexterity make of its armor class, the same in Champions of Krynn
/// (charhlp.pas:402-433, 733-770), Death Knights of Krynn (charhlp.pas:407-438) and Pool of Radiance (RES12.PAS:338-375,
/// 738-744). The figures are the stored ones, 60 less the armor class shown. Sums wrap, as the sources' bytes do.
/// </summary>
/// <remarks>
/// The five figures are: Dexterity, the shield, the other plusses, the best ring-like plus and the best armor.
/// </remarks>
public sealed class ArmorClassBonuses
{
    private const byte Counts = 0x80;
    private const byte ShieldSlot = 1;
    private const byte ArmorSlot = 2;
    private const byte BestPlusSlot = 9;

    private readonly sbyte[] values = new sbyte[5];
    private bool magicArmor;

    /// <param name="dexterity">What Dexterity adds (<c>DexterityRules.ArmorAdjustment</c>).</param>
    public ArmorClassBonuses(sbyte dexterity) => values[0] = dexterity;

    public IReadOnlyList<sbyte> Values => values;

    /// <summary>Armor with a plus is the best so far, which drops the ring-like plus.</summary>
    public bool IsMagicArmor => magicArmor;

    /// <summary>What the plusses give to saving throws.</summary>
    public sbyte SaveBonus { get; private set; }

    /// <summary>Adds one readied item.</summary>
    /// <param name="slot">Where its kind is worn (<see cref="BaseItem.Slot"/>).</param>
    /// <param name="armorBonus">The kind's <see cref="BaseItem.ArmorBonus"/>: it counts only with bit 7 set.</param>
    /// <param name="plus">The item's plus.</param>
    /// <param name="saveBonus">The item's saving throw bonus.</param>
    public void Add(byte slot, byte armorBonus, sbyte plus, sbyte saveBonus)
    {
        if ((armorBonus & Counts) == 0)
        {
            return;
        }

        var points = armorBonus & ~Counts;
        unchecked
        {
            if (slot == ShieldSlot)
            {
                values[1] = (sbyte)(points + plus);
            }
            else if (points == 0)
            {
                if (slot == BestPlusSlot)
                {
                    values[3] = Math.Max(values[3], plus);
                }
                else
                {
                    values[2] = (sbyte)(values[2] + plus);
                }

                SaveBonus = (sbyte)(SaveBonus + saveBonus);
            }
            else if (points + plus > values[4])
            {
                values[4] = (sbyte)(points + plus);
                magicArmor |= plus > 0 && slot == ArmorSlot;
            }
        }
    }

    /// <summary>The stored armor class from the front and from behind, which leaves out Dexterity and the shield.</summary>
    /// <param name="unarmored">The character's stored armor class without items.</param>
    public (byte Front, byte Rear) Totals(byte unarmored)
    {
        unchecked
        {
            var ring = magicArmor ? (sbyte)0 : values[3];
            var armor = values[4] < unarmored ? (sbyte)unarmored : values[4];
            var front = (byte)(values[0] + values[1] + values[2] + ring + armor);
            var rear = (byte)(armor + values[2] + ring - 2);
            return (front, rear);
        }
    }
}
