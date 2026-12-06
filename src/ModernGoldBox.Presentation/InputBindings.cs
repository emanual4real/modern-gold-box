namespace ModernGoldBox.Presentation;

public sealed class InputBindings<TAction, TInput>
    where TAction : notnull
    where TInput : notnull
{
    private readonly Dictionary<TAction, TInput[]> bindings;

    public InputBindings(
        IEnumerable<(TAction Action, TInput[] Inputs)> defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        bindings = defaults.ToDictionary(
            value => value.Action,
            value => Normalize(value.Inputs));
    }

    public IReadOnlyList<TInput> For(
        TAction action)
    {
        if (!bindings.TryGetValue(action, out var inputs))
        {
            return [];
        }
        return inputs;
    }

    public void Set(
        TAction action,
        params TInput[] inputs)
    {
        bindings[action] = Normalize(inputs);
    }

    public bool IsPressed(
        TAction action,
        Func<TInput, bool> isPressed)
    {
        ArgumentNullException.ThrowIfNull(isPressed);
        return bindings.TryGetValue(
                action,
                out var inputs) &&
            inputs.Any(isPressed);
    }

    private static TInput[] Normalize(
        TInput[] inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        return inputs.Distinct().ToArray();
    }
}
