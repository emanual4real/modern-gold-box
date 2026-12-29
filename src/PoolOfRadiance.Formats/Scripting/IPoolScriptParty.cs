using ModernGoldBox.Core;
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

    /// <summary>
    /// Whether the member makes a saving throw of a kind (OVL24.PAS:434, SavingThrow). A party that runs effects
    /// overrides this with their part in it.
    /// </summary>
    bool Saves(int member, int kind, sbyte modifier, IRandom random) =>
        PoolDamageRules.Saves(Members[member], kind, modifier, random);

    /// <summary>
    /// Whether an attack of a level hits the member (OVL24.PAS:389-402, RollBeatsResistance). A party that runs effects
    /// overrides this with their part in it.
    /// </summary>
    bool Hits(int member, byte level, IRandom random) => PoolDamageRules.Hits(Members[member], level, random);

    /// <summary>A script took items from the member.</summary>
    void ItemsChanged(PoolCharacter member);
}
