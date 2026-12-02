using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ArmorAdjustments
{
    private readonly sbyte[] values = new sbyte[5];

    public IReadOnlyList<sbyte> Values => values;
    public bool IsMagicBody { get; private set; }

    public void SetDexterity(sbyte value) => values[0] = value;

    public void ClearRing() => values[3] = 0;

    public void Add(
        CharacterRuntimeState runtime,
        Item item,
        BaseItemDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(item);
        var description = definition.ArmorDescription;
        if (description <= 0x7F)
        {
            return;
        }

        description &= 0x7F;
        if (definition.Slot == 1)
        {
            values[1] = checked(
                (sbyte)(description + item.Plus));
            return;
        }

        if (description == 0)
        {
            if (definition.Slot == 9)
            {
                if (item.Plus > values[3])
                {
                    values[3] = item.Plus;
                }
            }
            else
            {
                values[2] = checked(
                    (sbyte)(values[2] + item.Plus));
            }

            runtime.SaveBonus = checked(
                (sbyte)(runtime.SaveBonus + item.SaveBonus));
            return;
        }

        var armor = checked((sbyte)(description + item.Plus));
        if (armor > values[4])
        {
            values[4] = armor;
            if (item.Plus > 0 && definition.Slot == 2)
            {
                IsMagicBody = true;
            }
        }
    }
}
