using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed class ConsoleCampRestService : ICampRestService
{
    private readonly TextReader input;
    private readonly TextWriter output;

    public ConsoleCampRestService(TextReader input, TextWriter output)
    {
        this.input = input ?? throw new ArgumentNullException(nameof(input));
        this.output = output ?? throw new ArgumentNullException(nameof(output));
    }

    public CampRestOutcome Rest(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        if (minutes == 0)
        {
            return new(0, false);
        }

        while (true)
        {
            output.Write($"Was the {minutes}-minute rest interrupted? [y/N]: ");
            var response = input.ReadLine()
                ?? throw new IOException("Cannot determine whether the rest was interrupted because input ended.");

            if (response.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) ||
                response.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return new(ReadElapsedMinutes(minutes), true);
            }

            if (string.IsNullOrWhiteSpace(response) ||
                response.Trim().Equals("n", StringComparison.OrdinalIgnoreCase) ||
                response.Trim().Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return new(minutes, false);
            }

            output.WriteLine("Enter yes or no.");
        }
    }

    private int ReadElapsedMinutes(int plannedMinutes)
    {
        while (true)
        {
            output.Write($"Minutes completed before interruption (0-{plannedMinutes}): ");
            var response = input.ReadLine()
                ?? throw new IOException("Cannot determine elapsed rest time because input ended.");
            if (int.TryParse(response.Trim(), out var elapsed) &&
                elapsed >= 0 &&
                elapsed <= plannedMinutes)
            {
                return elapsed;
            }

            output.WriteLine($"Enter a number from 0 to {plannedMinutes}.");
        }
    }
}
