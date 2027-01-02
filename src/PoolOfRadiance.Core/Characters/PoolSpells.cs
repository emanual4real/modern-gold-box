using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;

namespace PoolOfRadiance.Core.Characters;

/// <summary>
/// A Pool of Radiance character's spell slots and scrolls as the shared <see cref="SpellStorageRules"/> see them.
/// </summary>
public sealed partial class PoolCharacter : ISpellPreparer
{
    /// <summary>+$17..+$2B (OVL15.PAS, LastSpellSlot).</summary>
    public const int MemorizedSlotCount = 21;

    public StoredSpell[] MemorizedSpells { get; private set; } = new StoredSpell[MemorizedSlotCount];

    /// <summary>The hours of rest left before the first spell is finished (RestHours).</summary>
    public byte RestHours { get; set; }

    int ISpellPreparer.MemorizedSlots => MemorizedSlotCount;

    StoredSpell ISpellPreparer.Memorized(int slot) => MemorizedSpells[slot];

    void ISpellPreparer.SetMemorized(int slot, StoredSpell spell) => MemorizedSpells[slot] = spell;

    bool ISpellPreparer.InPlay => Status == CreatureStatus.Okay;

    short ISpellPreparer.PreparationHours { set => RestHours = (byte)value; }

    IReadOnlyList<IStoredScroll> ISpellPreparer.ReadableScrolls() =>
        [.. Items.Where(item => item.ScrollSpells is not null).Select(item => new Scroll(item))];

    private sealed class Scroll(Item item) : IStoredScroll
    {
        public int Count => Math.Min(item.ScrollSpells!.Count, 3);

        public StoredSpell this[int index] => new(item.ScrollSpells![index].Spell, item.ScrollSpells[index].Pending);

        public void SetPending(int index, bool pending) => item.ScrollSpells![index].Pending = pending;
    }
}

/// <summary>Memorizing and scribing (OVL15.PAS), on the shared rules.</summary>
public static class PoolSpells
{
    // OVL22.PAS:2041: a scroll's second name number is its spells left plus $D1.
    private const byte UsedUpScrollBelow = 0xD2;

    /// <summary>The spell's level, 0 for a number past the table.</summary>
    public static int Level(byte spell) => spell < ClassTables.Spells.Count ? ClassTables.Spells[spell].Level : 0;

    /// <summary>
    /// OVL15.PAS:187, SpellSlotsLeft: a class and level's slots (class 0 cleric, 1 magic-user) less its spells memorized
    /// or waiting.
    /// </summary>
    public static int SlotsLeft(PoolCharacter character, int spellClass, int level)
    {
        ArgumentNullException.ThrowIfNull(character);
        var held = character.MemorizedSpells.Count(slot => slot.Spell > 0 && slot.Spell < ClassTables.Spells.Count &&
            ClassTables.Spells[slot.Spell].Class == spellClass && ClassTables.Spells[slot.Spell].Level == level);
        return character.SpellSlots[spellClass][level - 1] - held;
    }

    private static bool HasSlot(PoolCharacter character, byte spell) =>
        ClassTables.Spells[spell] is var (spellClass, level) && level >= 1 && level <= PoolCharacter.SpellLevels &&
        character.SpellSlots[spellClass][level - 1] > 0;

    /// <summary>Whether the character could learn the spell from a scroll: not known, and with a slot of its level.</summary>
    // DECIDED (user, 2027-01-02): the list of scroll spells leaves the others out. OVL22.PAS:259-272 lists every spell of a
    // readable scroll, and OVL15.PAS:450-489 then refuses them.
    public static bool CanLearnFromScroll(PoolCharacter character, byte spell)
    {
        ArgumentNullException.ThrowIfNull(character);
        return !character.KnownSpells[spell] && HasSlot(character, spell);
    }

    /// <summary>OVL15.PAS:383-393: puts the spell, waiting on a rest, in a free slot of its class and level.</summary>
    public static bool TryMemorize(PoolCharacter character, byte spell)
    {
        var (spellClass, level) = ClassTables.Spells[spell];
        return HasSlot(character, spell) && SlotsLeft(character, spellClass, level) > 0 &&
            SpellStorageRules.TryAddPending(character, spell);
    }

    /// <summary>OVL15.PAS:446-490, ScribeScrolls: marks the spell on a scroll, or says why not.</summary>
    // DECIDED (user, 2026-12-27): the shared screens with DKK's words, and DKK's marking of a readable scroll only.
    public static ScribeResult TryScribe(PoolCharacter character, byte spell)
    {
        ArgumentNullException.ThrowIfNull(character);
        return SpellStudyRules.ScribeRefusal(
            character.KnownSpells[spell],
            () => SpellStorageRules.IsScribing(character, spell),
            () => HasSlot(character, spell))
            ?? (SpellStorageRules.TryMarkScribing(character, spell) ? ScribeResult.Marked : ScribeResult.NotOnAnItem);
    }

    /// <summary>OVL15.PAS:172, CancelPartyStudy: run when the camp opens and when it closes.</summary>
    // DECIDED (user, 2026-12-29, D1): the source also drops the spells waiting to be memorized, which would lose every
    // cast spell; they are kept, as in the Krynn games.
    public static void CancelStudy(IEnumerable<PoolCharacter> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        foreach (var member in party)
        {
            member.RestHours = 0;
            SpellStorageRules.ResetScribe(member);
        }
    }

    /// <summary>OVL22.PAS:2030-2058, ConsumeScrollSpell; true when the scroll is used up and gone.</summary>
    public static bool ConsumeScrollSpell(PoolCharacter character, Item scroll, byte spell)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(scroll);
        var found = scroll.ScrollSpells!.LastOrDefault(entry => entry.Spell == spell);
        if (found is null)
        {
            return false;
        }
        found.Spell = 0;
        found.Pending = false;
        var names = scroll.NameIds.ToArray();
        names[1] = unchecked((byte)(names[1] - 1));
        scroll.NameIds = names;
        return names[1] < UsedUpScrollBelow && character.Items.Remove(scroll);
    }
}

/// <summary>OVL20.PAS:447-512: finishing a member's spells during a rest.</summary>
internal sealed class PoolPreparingCaster(PoolCharacter character, ICollection<RestNotice> notices)
    : IPreparingCaster<byte, Item>
{
    public IReadOnlyList<(int Slot, byte Spell)> PendingMemorized() =>
        [.. character.MemorizedSpells.Select((held, slot) => (slot, held)).Where(entry => entry.held.Pending)
            .Select(entry => (entry.slot, entry.held.Spell))];

    public void Memorize(int slot)
    {
        var spell = character.MemorizedSpells[slot].Spell;
        character.MemorizedSpells[slot] = new(spell, false);
        notices.Add(new RestNotice.SpellPrepared(character, false, Name(spell)));
    }

    public IReadOnlyList<Item> ReadableScrolls() => [.. character.Items.Where(item => item.ScrollSpells is not null)];

    public bool TryGetScribing(Item scroll, int entry, out byte spell)
    {
        var held = entry < scroll.ScrollSpells!.Count ? scroll.ScrollSpells[entry] : null;
        spell = held?.Spell ?? 0;
        return held is { Pending: true } && spell is > 0 and <= PoolCharacter.SpellCount;
    }

    public Item? Scribe(Item scroll, byte spell)
    {
        character.KnownSpells[spell] = true;
        var gone = PoolSpells.ConsumeScrollSpell(character, scroll, spell);
        notices.Add(new RestNotice.SpellPrepared(character, true, Name(spell)));
        return gone ? null : scroll;
    }

    public byte Level(byte spell) => (byte)PoolSpells.Level(spell);

    private static string Name(byte spell) => spell < SpellNames.All.Count ? SpellNames.All[spell] : "";
}
