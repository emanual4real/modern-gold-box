using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed class ConsoleCampPresentation
{
    private readonly TextReader input;
    private readonly TextWriter output;

    public ConsoleCampPresentation(TextReader input, TextWriter output)
    {
        this.input = input ?? throw new ArgumentNullException(nameof(input));
        this.output = output ?? throw new ArgumentNullException(nameof(output));
    }

    public CampCommand? ReadCommand()
    {
        output.WriteLine();
        output.WriteLine("Camp: [V]iew [C]ast [M]emorize [S]cribe [R]est [F]ix [A]lter Save [E]xit");
        output.Write("Selection: ");
        var choice = input.ReadLine();
        if (choice is null)
        {
            return CampCommand.Exit;
        }

        var normalized = choice.Trim().ToUpperInvariant();
        return normalized switch
        {
            "V" => CampCommand.View,
            "C" => CampCommand.Cast,
            "M" => CampCommand.Memorize,
            "S" => CampCommand.Scribe,
            "R" => CampCommand.Rest,
            "F" => CampCommand.Fix,
            "A" => CampCommand.Alter,
            "SAVE" => CampCommand.Save,
            "E" or "EXIT" => CampCommand.Exit,
            _ => null,
        };
    }

    public void WriteResult(CampCommandResult result)
    {
        if (!result.Succeeded)
        {
            output.WriteLine($"Camp command failed: {result.Message ?? "No reason supplied."}");
        }
        else if (result.Message is not null)
        {
            output.WriteLine(result.Message);
        }

        if (result.RequiresCopyProtectionChallenge)
        {
            output.WriteLine("Compatibility challenge requested.");
        }

        if (result.RequiresQuitConfirmation)
        {
            output.WriteLine("Quit confirmation requested.");
        }
    }

    public void WriteUnsupportedRequest(CampRequest request)
    {
        output.WriteLine($"{request.Command} is represented in Core but is not connected to an adapter yet.");
    }
}
