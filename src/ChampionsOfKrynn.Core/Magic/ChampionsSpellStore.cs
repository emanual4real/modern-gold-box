using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

/// <summary>A CoK character's spellbook and scrolls as the shared <see cref="SpellStorageRules"/> see them.</summary>
public sealed partial class Character : ISpellPreparer
{
    int ISpellPreparer.MemorizedSlots => Spells.Memorized.Count;

    short ISpellPreparer.PreparationHours { set => Spells.SpellPreparation = value; }

    StoredSpell ISpellPreparer.Memorized(int slot) =>
        Spells.Memorized[slot] is { } held ? new(checked((byte)held.Spell.ChampionsNumber), held.Pending) : default;

    void ISpellPreparer.SetMemorized(int slot, StoredSpell spell) =>
        Spells.SetMemorized(slot, spell.Spell == 0 ? null : SpellId.FromChampions(spell.Spell), spell.Pending);

    IReadOnlyList<IStoredScroll> ISpellPreparer.ReadableScrolls() =>
        [.. Inventory.Where(item => ScrollCastingRules.IsReadable(item) && item.Variant is ScrollData).Select(item => new Scroll(item))];

    private sealed class Scroll(Item item) : IStoredScroll
    {
        private ScrollData Data => (ScrollData)item.Variant;

        public int Count => 3;

        public StoredSpell this[int index]
        {
            get
            {
                var spell = At(Data, index);
                return new(checked((byte)spell.Spell.ChampionsNumber), spell.Pending);
            }
        }

        public void SetPending(int index, bool pending)
        {
            var data = Data;
            var changed = At(data, index) with { Pending = pending };
            item.ReplaceVariant(index switch
            {
                0 => data with { First = changed },
                1 => data with { Second = changed },
                _ => data with { Third = changed },
            });
        }

        private static ScrollSpell At(ScrollData data, int index) => index switch
        {
            0 => data.First,
            1 => data.Second,
            _ => data.Third,
        };
    }
}
