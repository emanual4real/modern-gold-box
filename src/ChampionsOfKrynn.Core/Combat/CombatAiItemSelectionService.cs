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

    /// <summary>
    /// combatai.pas:193-243 SelectItemToUse. <paramref name="hasCombatProfile"/>,
    /// when given, turns down an item whose cast spell the port cannot
    /// cast in combat; null accepts every item.
    /// </summary>
    public CombatAiItemSelection? Select(
        CombatantState creature,
        bool hasEnemies,
        bool antiMagic,
        Func<SpellId, int, bool> canUse,
        Func<SpellId, bool>? hasCombatProfile = null)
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
                var castSpell =
                    new SpellId(checked((byte)(standard.Effect.Value & 0x7F)));
                // Unimplemented: combat profiles for some item spells. The source would
                // use such an item (combatai.pas:167-240); the port passes it over as if
                // DecideCastSpell had declined, so the item loop goes on in source order.
                // Remove this as the spell profile checklist
                // (docs/pending/combat-spells.md) is finished.
                if (canUse(prioritySpell, minimumPriority) &&
                    (hasCombatProfile?.Invoke(castSpell) ?? true))
                {
                    return new(item, castSpell);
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
