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

    public bool Rest(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        if (minutes == 0)
        {
            return false;
        }

        while (true)
        {
            output.Write($"Was the {minutes}-minute rest interrupted? [y/N]: ");
            var response = input.ReadLine()
                ?? throw new IOException("Cannot determine whether the rest was interrupted because input ended.");

            if (response.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) ||
                response.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(response) ||
                response.Trim().Equals("n", StringComparison.OrdinalIgnoreCase) ||
                response.Trim().Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            output.WriteLine("Enter yes or no.");
        }
    }
}
