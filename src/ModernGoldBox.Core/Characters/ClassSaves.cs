namespace ModernGoldBox.Core.Characters;

/// <summary>
/// The saving throws of a character with one or more classes: for each save, the lowest (best) value among the classes'
/// rows (CoK classcal.pas:258-305, DKK classcal.pas:217-260, PoR OVL23.PAS:104-118). Each game supplies the rows from its
/// own table and adds its own bonuses.
/// </summary>
public static class ClassSaves
{
    /// <summary>The value of a save that no class gives.</summary>
    public const byte Worst = 20;

    /// <param name="count">How many saves the game has.</param>
    /// <param name="classRows">The row of each class the character has a level in.</param>
    public static byte[] Best(int count, IEnumerable<IReadOnlyList<byte>> classRows)
    {
        ArgumentNullException.ThrowIfNull(classRows);
        var saves = new byte[count];
        saves.AsSpan().Fill(Worst);
        foreach (var row in classRows)
        {
            for (var save = 0; save < count; save++)
            {
                saves[save] = Math.Min(saves[save], row[save]);
            }
        }

        return saves;
    }
}
