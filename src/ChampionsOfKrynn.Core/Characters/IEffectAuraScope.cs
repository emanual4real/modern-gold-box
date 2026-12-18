using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

/// <summary>
/// The creatures fxengine.pas:309-342 TriggerEffect searches for an aura
/// carrier: <c>GDVars.partyHead</c> in list order. In combat
/// (<c>interfaceState = IN_COMBAT</c>) a carrier reaches the creature only
/// when the creature is on the carrier's BuildTargetList (range 6 for
/// Prayer, else 1); outside combat any carrier counts.
/// </summary>
public interface IEffectAuraScope
{
    /// <summary>
    /// The first node of <paramref name="effectId"/> on the first carrier
    /// whose aura reaches <paramref name="creature"/>, or null. The caller
    /// has already found that the creature has no node of its own.
    /// </summary>
    ActiveEffect? FindAuraCarrierNode(Character creature, EffectId effectId);
}
