using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class Character
{
    private readonly List<Item> inventory = [];
    private readonly List<ActiveEffect> effects = [];

    public Character(CharacterIdentity identity, AbilityScores abilities, SpellbookState spells)
    {
        Identity = identity;
        Abilities = abilities;
        Spells = spells;
    }

    public CharacterIdentity Identity { get; }
    public AbilityScores Abilities { get; }
    public SpellbookState Spells { get; }
    public Money Money { get; set; } = Money.Empty;
    public CharacterProgression Progression { get; set; } = new();
    public CharacterAppearance Appearance { get; set; } = new();
    public SpellSlotState SpellSlots { get; set; } = new();
    public CreatureStatus Status { get; set; }
    public bool InPlay { get; set; } = true;
    public byte CurrentHitPoints { get; set; }
    public byte MaximumHitPoints { get; set; }
    public IReadOnlyList<Item> Inventory => inventory;
    public IReadOnlyList<ActiveEffect> Effects => effects;

    public void AddItem(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (inventory.Any(existing => existing.Id == item.Id))
        {
            throw new InvalidOperationException($"Item {item.Id.Value} is already in the inventory.");
        }

        inventory.Add(item);
    }

    public bool RemoveItem(ItemId id)
    {
        var item = inventory.SingleOrDefault(item => item.Id == id);
        if (item is null)
        {
            return false;
        }

        return inventory.Remove(item);
    }

    public void AddEffect(ActiveEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        effects.Add(effect);
    }

    public IReadOnlyList<AgedEffect> AdvanceEffects(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        var expired = new List<AgedEffect>();
        for (var index = effects.Count - 1; index >= 0; index--)
        {
            var effect = effects[index];
            if (effect.Duration == 0)
            {
                continue;
            }

            if (effect.Duration <= minutes)
            {
                expired.Add(new(Identity.Id, effect.Id, effect.Strength, effect.OnRemove));
                effects.RemoveAt(index);
            }
            else
            {
                effects[index] = effect with
                {
                    Duration = checked((ushort)(effect.Duration - minutes)),
                };
            }
        }

        expired.Reverse();
        return expired;
    }

    public bool RemoveEffect(EffectId id)
    {
        var index = effects.FindIndex(effect => effect.Id == id);
        if (index < 0)
        {
            return false;
        }

        effects.RemoveAt(index);
        return true;
    }

    public bool HasEffect(EffectId id) =>
        effects.Any(effect => effect.Id == id);
}
