namespace Krynn.Core.Moons;

/// <summary>
/// The three moons' day counters and phases, stepped once a day when the clock
/// carries into days (gametime.pas:ClockDisplay in both games). Limits (8, 1,
/// 6), the phase cycle 0 to 3 and the border columns 8, 19 and 30 are the same
/// in CoK and DKK (docs/dev/krynn/dkk/compare/gametime.md); only the border symbols differ,
/// so each game supplies its own symbol bases.
/// </summary>
/// <param name="symbolBases">Per moon, the border symbol drawn for phase 0 (CoK 286, 282, 290; DKK 277, 269, 273, as the sources write them).</param>
public sealed class MoonCalendar(IReadOnlyList<int> symbolBases)
{
    private static readonly byte[] Limit = [8, 1, 6];
    private static readonly byte[] Column = [8, 19, 30];

    public byte[] Counter { get; } = new byte[3];

    public byte[] Phase { get; } = new byte[3];

    /// <summary>The phase of a robe order's moon: 1 and 2 give a mage bonus spells (camp.pas, both games); 0 for no order.</summary>
    public byte PhaseOf(RobeOrder order) => RobeMoon((int)order);

    /// <summary>
    /// zone0^.ecl[robeOrder + $4CF8] as DKK reads it (camp.pas:355): the phases
    /// at $4CF9..$4CFB, then the day counters at $4CFC..$4CFE; 0 beyond. Orders
    /// above 3 do not occur in valid characters.
    /// </summary>
    public byte RobeMoon(int robeOrder) => robeOrder switch
    {
        >= 1 and <= 3 => Phase[robeOrder - 1],
        >= 4 and <= 6 => Counter[robeOrder - 4],
        _ => 0,
    };

    /// <summary>
    /// The bonus spells a mage's robe order gets from its moon phase (camp.pas
    /// in both games): phase 1 gives 1, phase 2 gives 2, anything else none.
    /// </summary>
    public static byte BonusSpells(byte moonPhase) => moonPhase is 1 or 2 ? moonPhase : (byte)0;

    /// <summary>
    /// Steps each moon: at its limit the counter restarts and the phase steps through 0..3, and the symbol is drawn in the top border.
    /// </summary>
    /// <param name="drawSymbol">Called with the border column and symbol for a moon whose phase changed.</param>
    public void Step(Action<int, int>? drawSymbol = null)
    {
        for (var moon = 0; moon < 3; moon++)
        {
            if (Counter[moon] >= Limit[moon])
            {
                Phase[moon] = Phase[moon] >= 3 ? (byte)0 : (byte)(Phase[moon] + 1);
                drawSymbol?.Invoke(Column[moon], Phase[moon] + symbolBases[moon]);
                Counter[moon] = 0;
            }
            else
            {
                Counter[moon]++;
            }
        }
    }
}
