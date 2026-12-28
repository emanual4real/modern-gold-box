using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Formats.Scripting;

/// <summary>The party as a script reads and changes it (PartyListHead and SelectedCharacter).</summary>
public interface IPoolScriptParty
{
    IReadOnlyList<PoolCharacter> Members { get; }

    /// <summary>The selected member's place in the list.</summary>
    int Selected { get; set; }

    /// <summary>
    /// The selected member leaves; the one before is selected, or the new first one (OVL16.PAS:1469,
    /// RemoveSelectedCharacter).
    /// </summary>
    void RemoveSelected();

    /// <summary>A character joins at the end of the party and is selected (OVL17.PAS:538-583, AddPartyMember).</summary>
    void Join(PoolCharacter member);

    /// <summary>A script lets time pass (OVL20.PAS:AdvanceGameClock).</summary>
    /// <returns>The seven parts of the clock afterwards.</returns>
    IReadOnlyList<long> PassMinutes(int minutes);

    /// <summary>A script took items from the member.</summary>
    void ItemsChanged(PoolCharacter member);
}
