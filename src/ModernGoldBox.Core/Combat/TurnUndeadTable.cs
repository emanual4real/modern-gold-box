namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The d20 needed to turn an undead level (1 to 13) in a column (0 to 10): 99 for never; zero or a negative number destroys.
/// Pool of Radiance's table (POOLVARS.PAS:2712) is rows 1 to 10 and columns 1 to 10 of it.
/// </summary>
public sealed class TurnUndeadTable
{
    private const sbyte Never = 99;
    private readonly sbyte[][] rows;
    private readonly int? immuneLevel;

    private TurnUndeadTable(sbyte[][] rows, int? immuneLevel = null)
    {
        this.rows = rows;
        this.immuneLevel = immuneLevel;
    }

    /// <summary>DKK gdconsts.pas:240 turnUndeadTable [1..13, 0..10].</summary>
    public static TurnUndeadTable Default { get; } = new(
    [
        [99, 10, 7, 4, 1, 1, 0, 0, -1, -1, -1], [99, 13, 10, 7, 1, 1, 0, 0, 0, -1, -1], [99, 16, 13, 10, 4, 1, 1, 0, 0, 0, -1],
        [99, 19, 16, 13, 7, 4, 1, 1, 0, 0, -1], [99, 20, 19, 16, 10, 7, 4, 1, 1, 0, 0], [99, 99, 20, 19, 13, 10, 7, 4, 1, 1, 0],
        [99, 99, 99, 20, 16, 13, 10, 7, 4, 1, 0], [99, 99, 99, 99, 20, 16, 13, 10, 7, 4, 1], [99, 99, 99, 99, 99, 20, 16, 13, 10, 7, 1],
        [99, 99, 99, 99, 99, 99, 20, 16, 13, 10, 4], [99, 99, 99, 99, 99, 99, 99, 20, 16, 13, 10],
        [99, 99, 99, 99, 99, 99, 99, 99, 19, 16, 10], [99, 99, 99, 99, 99, 99, 99, 99, 20, 19, 13],
    ]);

    /// <summary>The number needed for an undead level in a column.</summary>
    public sbyte this[int undeadLevel, int column] =>
        undeadLevel == immuneLevel ? Never : rows[undeadLevel - 1][column];

    /// <summary>The same table with one undead level that nothing turns.</summary>
    public TurnUndeadTable WithImmuneLevel(int undeadLevel) => new(rows, undeadLevel);

    /// <summary>A table with the same number for every column of a level.</summary>
    public static TurnUndeadTable Uniform(Func<int, sbyte> needed) =>
        new([.. Enumerable.Range(1, 13).Select(level => Enumerable.Repeat(needed(level), 11).ToArray())]);
}
