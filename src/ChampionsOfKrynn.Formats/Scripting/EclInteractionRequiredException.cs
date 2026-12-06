namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclInteractionRequiredException(
    EclEvent eclEvent,
    EclSession session) : Exception(
        $"ECL requires interaction for {eclEvent.Kind}.")
{
    public EclEvent EclEvent { get; } =
        eclEvent ?? throw new ArgumentNullException(nameof(eclEvent));

    public EclSession Session { get; } =
        session ?? throw new ArgumentNullException(nameof(session));
}
