namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// The reply transformation of textrend.pas:415-448 ReadString.
/// </summary>
public static class ReadStringReply
{
    /// <summary>textrend.pas:425: only ' ' through 'z' is accepted.</summary>
    public static bool Accepts(char key) =>
        key is >= ' ' and <= 'z';

    /// <summary>
    /// textrend.pas:444-445: Turbo Pascal UpCase maps only 'a'-'z'.
    /// </summary>
    public static string UpCase(string? reply)
    {
        if (string.IsNullOrEmpty(reply))
        {
            return string.Empty;
        }

        return string.Create(
            reply.Length,
            reply,
            static (span, source) =>
            {
                for (var index = 0; index < source.Length; index++)
                {
                    var key = source[index];
                    span[index] = key is >= 'a' and <= 'z'
                        ? (char)(key - ('a' - 'A'))
                        : key;
                }
            });
    }
}
