namespace Krynn.Core.Moons;

/// <summary>
/// Where a game keeps the moons' phases. Each game stores them in its own
/// memory layout (CoK's zone 0 words, DKK's script memory); rules that need a
/// robed mage's moon ask this instead of reading memory.
/// </summary>
public interface IRobeMoonSource
{
    /// <summary>
    /// The phase of the moon of a mage robe order, 0 to 3
    /// (zone0^.ecl[robeOrder + $4CF8] in both games); 0 for no order.
    /// </summary>
    byte RobeMoonPhase(byte robeOrder);
}

/// <summary>An <see cref="IRobeMoonSource"/> backed by a function.</summary>
public sealed class FuncRobeMoonSource(Func<byte, byte> phase) : IRobeMoonSource
{
    public byte RobeMoonPhase(byte robeOrder) => phase(robeOrder);
}
