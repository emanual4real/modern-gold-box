namespace ModernGoldBox.Core.Treasure;

/// <summary>
/// The shares computer-run members take of found money before the party gets it: CoK postcbt.pas:NpcTreasureShare and
/// PoR OVL05.PAS:603-650, TakeHirelingShares.
/// </summary>
public static class HirelingShareRules
{
    /// <summary>
    /// Takes the hirelings' part of each kind of money. A hireling counts as its shares; every other member as one.
    /// </summary>
    /// <param name="hirelingShares">
    /// For each member, the shares of a computer-run member that is well, or null for any other member.
    /// </param>
    /// <returns>True when a kind of money was divided.</returns>
    public static bool Take(IReadOnlyList<int?> hirelingShares, IList<long> money)
    {
        ArgumentNullException.ThrowIfNull(hirelingShares);
        ArgumentNullException.ThrowIfNull(money);
        var hirelings = hirelingShares.Sum(shares => shares ?? 0);
        if (hirelings == 0)
        {
            return false;
        }
        var total = hirelingShares.Sum(shares => shares ?? 1);
        var taken = false;
        for (var kind = 0; kind < money.Count; kind++)
        {
            if (money[kind] <= 0)
            {
                continue;
            }
            // SOURCE DEFECT: CoK postcbt.pas (NpcTreasureShare) and PoR OVL05.PAS:627 keep the quotient in a byte.
            money[kind] -= hirelings * unchecked((byte)(money[kind] / total));
            taken = true;
        }
        return taken;
    }
}
