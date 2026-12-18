using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// GDVars.acidPoolHead outside combat. CombatDoneCleanup empties it when a
/// battle ends (combat.pas:77-80), so it holds only the nodes
/// EffCreateAcidPool links in after that (effhndlr.pas:1529-1546), until
/// the next combat start sets it to nil (combatst.pas:839). Only the owner
/// and the instance id are kept.
/// </summary>
/// <remarks>
/// SOURCE DEFECT (effhndlr.pas:1541-1572): a noncombat node's cell comes
/// from combatAddr^ and its terrain from the arena CombatDoneCleanup freed;
/// EffRemoveAcidPool later writes the arena at that cell
/// (effhndlr.pas:1789-1797). C# cannot read or write freed memory, so no
/// cell or terrain is kept and nothing is written.
/// </remarks>
public sealed class NoncombatAcidPoolList
{
    private readonly List<(CharacterId Owner, byte InstanceId)> nodes = [];

    public int Count => nodes.Count;

    /// <summary>
    /// effhndlr.pas:1529-1546: the new node's instance id is the count of
    /// the owner's nodes before the last one; the scan stops at the last
    /// node without testing it (lines 1534-1537).
    /// </summary>
    public byte Add(CharacterId owner)
    {
        var owned = 0;
        for (var index = 0; index < nodes.Count - 1; index++)
        {
            if (nodes[index].Owner == owner)
            {
                owned++;
            }
        }
        var instanceId = unchecked((byte)owned);
        nodes.Add((owner, instanceId));
        return instanceId;
    }

    /// <summary>
    /// effhndlr.pas:1776-1784 and 1798-1804: the first node with the owner
    /// and instance id is unlinked. False when there is none, where the
    /// handler exits before its message.
    /// </summary>
    public bool TryDrain(CharacterId owner, byte instanceId)
    {
        var index = nodes.FindIndex(node =>
            node.Owner == owner && node.InstanceId == instanceId);
        if (index < 0)
        {
            return false;
        }
        nodes.RemoveAt(index);
        return true;
    }

    /// <summary>combatst.pas:839: combat start sets the head to nil.</summary>
    public void Clear() => nodes.Clear();
}
