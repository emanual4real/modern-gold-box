using ModernGoldBox.Core.Items;
using Krynn.Core.Magic;
using DeathKnightsOfKrynn.Core.Camp;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>A DKK character's spell block and scrolls as the shared <see cref="SpellStorageRules"/> see them.</summary>
public sealed partial class DeathKnightsCharacter : ISpellPreparer
{
    int ISpellPreparer.MemorizedSlots => Spells is null ? 0 : SpellBlock.MemorizedSlotCount;

    bool ISpellPreparer.InPlay => Enabled;

    short ISpellPreparer.PreparationHours { set => SpellPreparation = value; }

    StoredSpell ISpellPreparer.Memorized(int slot) =>
        Spells?.Memorized.FirstOrDefault(entry => entry.Slot == slot) is { } held ? new(held.Spell, held.Pending) : default;

    void ISpellPreparer.SetMemorized(int slot, StoredSpell spell)
    {
        var block = Spells ?? throw new InvalidOperationException("The character has no spells.");
        var others = block.Memorized.Where(entry => entry.Slot != slot);
        block.Memorized = spell == default
            ? [.. others]
            : [.. others.Append(new MemorizedSpell(slot, spell.Spell, spell.Pending)).OrderBy(entry => entry.Slot)];
    }

    IReadOnlyList<IStoredScroll> ISpellPreparer.ReadableScrolls() =>
        [.. Items.Where(item => ItemRules.ItemReadable(item) && item.ScrollSpells is not null).Select(item => new Scroll(item.ScrollSpells!))];

    private sealed class Scroll(IReadOnlyList<ScrollSpell> spells) : IStoredScroll
    {
        public int Count => Math.Min(spells.Count, 3);

        public StoredSpell this[int index] => new(spells[index].Spell, spells[index].Pending);

        public void SetPending(int index, bool pending) => spells[index].Pending = pending;
    }
}
