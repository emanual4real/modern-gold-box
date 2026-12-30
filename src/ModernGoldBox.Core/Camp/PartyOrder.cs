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

    /// <summary>The place before <paramref name="index"/>; before the first is the last.</summary>
    public static int Previous(int count, int index) => index <= 0 ? Math.Max(0, count - 1) : index - 1;

    /// <summary>The place after <paramref name="index"/>; after the last is the first.</summary>
    public static int Next(int count, int index) => index >= count - 1 ? 0 : index + 1;

    /// <summary>
    /// The member an arrow chooses (viewchar.pas:SelectAdjacentCharacter, DKK 1112-1150): Up (72) the one before, Down
    /// (80) the one after. Another key keeps <paramref name="index"/>.
    /// </summary>
    public static int Adjacent(int count, int index, byte key) => key switch
    {
        72 => Previous(count, index),
        80 => Next(count, index),
        _ => index,
    };

    private static int Move<T>(IList<T> party, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(party);
        var member = party[from];
        party.RemoveAt(from);
        party.Insert(to, member);
        return to;
    }
}
