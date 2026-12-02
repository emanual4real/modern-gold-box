namespace ChampionsOfKrynn.Presentation.Characters;

public static class ConsoleSavedCharacterSelection
{
    public static string? Read(
        IReadOnlyList<string> fileStems,
        TextReader input,
        TextWriter output,
        string cancelDescription)
    {
        ArgumentNullException.ThrowIfNull(fileStems);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentException.ThrowIfNullOrWhiteSpace(cancelDescription);
        if (fileStems.Count == 0) return null;

        output.WriteLine("Saved characters:");
        for (var index = 0; index < fileStems.Count; index++)
        {
            output.WriteLine($"  {index + 1}: {fileStems[index]}");
        }

        while (true)
        {
            output.Write($"Load number, or Enter for {cancelDescription}: ");
            var response = input.ReadLine();
            if (response is null || string.IsNullOrWhiteSpace(response)) return null;
            if (int.TryParse(response.Trim(), out var selected) &&
                selected >= 1 && selected <= fileStems.Count)
            {
                return fileStems[selected - 1];
            }

            output.WriteLine("Choose a listed save.");
        }
    }
}
