namespace ModernGoldBox.Core.Combat;

/// <summary>What entering a fight changes on a creature (combatst.pas InitCreatureCombatData: CoK 519-543, DKK 481-504).</summary>
public static class CombatEntryRules
{
    private const byte NonPlayerFlag = 0x80;
    private const byte MoraleMask = 0x7F;
    private const byte HighestMorale = 102;

    /// <summary>
    /// The npc byte a creature fights with: a creature on the party's side that is not a party member, with no morale or
    /// one above 102, takes the zone's base morale (CoK 537-540, DKK 497-500). Any other keeps its own.
    /// </summary>
    public static byte NpcOnEntry(byte npc, CombatSide side, bool isPartyMember, byte moraleBase) =>
        side == CombatSide.Player && !isPartyMember && (npc & MoraleMask) is 0 or > HighestMorale
            ? unchecked((byte)(moraleBase + NonPlayerFlag))
            : npc;
}
