namespace ModernGoldBox.Engine;

public sealed class DiceRoller
{
    private readonly IRandom random;

    public DiceRoller(IRandom random)
    {
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
    }

    public byte LastDamageDice { get; private set; }

    public byte LastDamageSides { get; private set; }

    public byte Roll(byte count, byte sides)
    {
        if (count > 0 &&
            sides == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sides));
        }
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            total = unchecked(
                (byte)(total + random.Next(1, sides)));
        }
        return checked((byte)total);
    }

    public byte RollDamage(byte count, byte sides)
    {
        LastDamageDice = count;
        LastDamageSides = sides;
        return Roll(count, sides);
    }
}
