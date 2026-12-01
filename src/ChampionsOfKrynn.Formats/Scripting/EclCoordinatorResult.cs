namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclCoordinatorResult(
    int InstructionsExecuted,
    bool Stopped,
    IReadOnlyList<EclExecutionResult> Execution);
