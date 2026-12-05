using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiItemSelectionService
{
    private readonly IRandom random;

    public CombatAiItemSelectionService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public CombatAiItemSelection? Select(
        CombatantState creature,
        bool hasEnemies,
        bool antiMagic,
        Func<SpellId, int, bool> canUse)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(canUse);
        var priorityBands = random.Next(1, 7);
        var minimumPriority = 7;
        if (!CombatActionPolicy.CanUseItem(creature) ||
            !hasEnemies ||
            antiMagic)
        {
            return null;
        }

        for (var band = 1;
             band <= priorityBands;
             band++)
        {
            foreach (var item in creature.Character.Inventory)
            {
                if (!item.Equipped ||
                    item.Type.Value is 39 or 40 ||
                    item.Variant is not StandardItemData standard ||
                    standard.Special >= 0x80 ||
                    standard.Effect.Value == 0)
                {
                    continue;
                }

                var spellValue = standard.Effect.Value > 56
                    ? standard.Effect.Value - 23
                    : standard.Effect.Value;
                var spell = new SpellId(checked((byte)spellValue));
                if (canUse(spell, minimumPriority))
                {
                    return new(item, spell);
                }
            }

            if (minimumPriority > 0)
            {
                minimumPriority--;
            }
        }

        return null;
    }
}
