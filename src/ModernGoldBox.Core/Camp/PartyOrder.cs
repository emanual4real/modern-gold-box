namespace ModernGoldBox.Core.Camp;

/// <summary>
/// camp.pas:OrderMoveUp and OrderMoveDown (CoK 734-790, DKK 700-755), which are the same in both games: a member changes places with its
/// neighbour, and wraps around at either end of the party.
/// </summary>
public static class PartyOrder
{
    /// <summary>The member at <paramref name="index"/> moves one place earlier; the first moves to the end.</summary>
    /// <returns>Its new place.</returns>
    public static int MoveUp<T>(IList<T> party, int index) => Move(party, index, index == 0 ? party.Count - 1 : index - 1);

    /// <summary>The member at <paramref name="index"/> moves one place later; the last moves to the front.</summary>
    /// <returns>Its new place.</returns>
    public static int MoveDown<T>(IList<T> party, int index) => Move(party, index, index == party.Count - 1 ? 0 : index + 1);

    private static int Move<T>(IList<T> party, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(party);
        var member = party[from];
        party.RemoveAt(from);
        party.Insert(to, member);
        return to;
    }
}
