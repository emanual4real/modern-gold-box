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

                // combatai.pas:236-240 subtracts 23 from effects above 56 only
                // for DecideCastSpell's priority check; the chosen item is then
                // used through ViewChar.UseItem, which casts effect and $7F
                // (viewchar.pas:772).
                // SOURCE DEFECT: the priority check and the cast use different
                // spell ids for effects above 56.
                var priorityValue = standard.Effect.Value > 56
                    ? standard.Effect.Value - 23
                    : standard.Effect.Value;
                var prioritySpell = new SpellId(checked((byte)priorityValue));
                if (canUse(prioritySpell, minimumPriority))
                {
                    return new(
                        item,
                        new SpellId(checked((byte)(standard.Effect.Value & 0x7F))));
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
