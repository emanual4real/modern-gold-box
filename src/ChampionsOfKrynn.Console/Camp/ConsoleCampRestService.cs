using ChampionsOfKrynn.Core.Camp;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console.Camp;

public sealed class ConsoleCampRestService : ICampRestService
{
    private readonly ITextTerminal terminal;

    public ConsoleCampRestService(TextReader input, TextWriter output)
        : this(new TextReaderWriterTerminal(input, output))
    {
    }

    public ConsoleCampRestService(ITextTerminal terminal)
    {
        this.terminal =
            terminal ?? throw new ArgumentNullException(nameof(terminal));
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
            terminal.Write($"Was the {minutes}-minute rest interrupted? [y/N]: ");
            var response = terminal.ReadLine()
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

            terminal.WriteLine("Enter yes or no.");
        }
    }

    private int ReadElapsedMinutes(int plannedMinutes)
    {
        while (true)
        {
            terminal.Write($"Minutes completed before interruption (0-{plannedMinutes}): ");
            var response = terminal.ReadLine()
                ?? throw new IOException("Cannot determine elapsed rest time because input ended.");
            if (int.TryParse(response.Trim(), out var elapsed) &&
                elapsed >= 0 &&
                elapsed <= plannedMinutes)
            {
                return elapsed;
            }

            terminal.WriteLine($"Enter a number from 0 to {plannedMinutes}.");
        }
    }
}
