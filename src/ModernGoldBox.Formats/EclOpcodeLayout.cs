namespace ModernGoldBox.Formats;

/// <summary>
/// The operands one script command reads: <paramref name="Fixed"/> of them,
/// then, when <paramref name="HasList"/>, as many more as the last of those says.
/// </summary>
public readonly record struct EclOperandLayout(int Fixed, bool HasList = false, bool ListRequired = false);

/// <summary>
/// The operands of each script command of one game. The games number their
/// commands differently, so each supplies its own table; an opcode without an
/// entry reads none.
/// </summary>
public sealed class EclOpcodeLayout
{
    private readonly Dictionary<byte, EclOperandLayout> layouts;

    public EclOpcodeLayout(IReadOnlyDictionary<byte, EclOperandLayout> layouts)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        if (layouts.Values.Any(layout => layout.HasList && layout.Fixed < 1))
        {
            throw new ArgumentException("A counted list needs a count operand.", nameof(layouts));
        }
        this.layouts = new(layouts);
    }

    public EclOperandLayout this[byte opcode] => layouts.GetValueOrDefault(opcode);
}
