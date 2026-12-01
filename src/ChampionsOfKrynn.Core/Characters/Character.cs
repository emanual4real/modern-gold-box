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
    public CreatureStatus Status { get; set; }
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

    public void AddEffect(ActiveEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        effects.Add(effect);
    }
}
