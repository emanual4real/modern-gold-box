using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// The journal words of copyprot.pas:33-106 (CoK): each letter is a signed delta from 70 plus the word's length.
/// <see cref="CopyProtectionSession{TQuestion}"/> asks them.
/// </summary>
public static class JournalTable
{
    private static readonly sbyte[] AnswerLetterDeltas =
    [
        15, -3, 1, -9, 8, 2, -7, 11, 7, -2, 10, 0, 9, -7, 11, -7, 5, -1, 6, 14,
        6, 2, -9, 4, -5, -7, 2, -3, 9, 7, 6, 12, 11, 5, 4, -7, -5, -10, -9, 4,
        10, 9, 1, -5, 6, 10, -4, 5, 11, 8, 12, 7, -1, -6, 1, -6, 0, 5, -10, 7,
        9, 14, 6, 5, 5, 8, 1, -2, 8, 9, 8, -10, 7, 2, 4, 7, 9, -4, -5, 4, -4,
        7, -6, 8, -10, -12, 5, -12, 0, 2, 1, 10, -9, 2, -5, -1, -4, 16, -6, -8,
        5, -7, 4, 4, 7, 8, -5, 4, 1, 0, 8, -3, 5, 5, -6, 5, 12, -5, 8, 7, -9,
        3, 9, 8, 7, -1, -4, 9, 8, -4, 6, 3, 8, 0, 12, -6, -2, 7, -7, -4, 7,
        11, 6, 6, -9, -3, 8, -3, -7, 7, -4, 7, -10, 11, -6, 7, -3, 0, 10, -7,
        6, -9, 7, -10, 11, -6, -8, -5, -5, 8, 7, 6, -4, 10, -10, 7, -7, 13, -1,
        10, -2, 10, -1, 3, -5, 2, -2, 1, -6, 8, -7, -8, -5, 8, 9, -2, 1, 1,
        14, -1, 6,
    ];

    private static readonly (byte Word, byte Entry, byte Page, byte Letters, byte FirstLetter)[]
        CodeEntries =
        [
            (5,1,26,2,0), (9,2,26,4,2), (7,3,26,2,6), (9,6,26,2,8),
            (2,7,27,3,10), (1,8,27,2,13), (7,12,28,2,15), (7,14,29,3,17),
            (2,16,29,4,20), (7,19,30,6,24), (7,20,30,3,30), (6,24,31,4,33),
            (4,26,31,5,37), (3,28,31,4,42), (2,29,31,4,46), (6,30,32,2,50),
            (7,33,32,5,52), (5,35,32,5,57), (9,36,32,4,62), (4,39,33,5,66),
            (4,52,35,5,71), (1,57,36,3,76), (2,66,38,5,79), (8,67,38,7,84),
            (2,74,40,4,91),
            (1,1,44,3,95), (2,3,44,3,98), (4,5,44,5,101), (4,9,44,5,106),
            (2,11,44,4,111), (6,14,45,4,115), (2,15,45,6,119), (5,17,45,3,125),
            (6,19,45,6,128), (3,20,45,5,134), (8,21,45,2,139), (3,23,45,3,141),
            (7,25,45,6,144), (5,31,46,5,150), (2,32,46,6,155), (9,36,47,5,161),
            (4,40,47,4,166), (8,41,47,2,170), (4,43,47,5,172), (4,44,47,4,177),
            (8,47,48,4,181), (6,50,48,5,185), (2,52,48,3,190), (4,53,48,5,193),
            (2,54,48,3,198),
        ];

    public static int JournalEntryCount => 25;

    // copyprot.pas:72-76: Random(1) is always zero, so Random(25) + 1 asks only journal entries 1..25.
    // SOURCE DEFECT: the tavern-tale questions 26..50 are never asked.
    public static JournalQuestion Choose(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        random.Next(0, 0);
        return GetQuestion(random.Next(1, JournalEntryCount));
    }

    public static JournalQuestion GetQuestion(int codeIndex)
    {
        if (codeIndex is < 1 or > 50)
        {
            throw new ArgumentOutOfRangeException(
                nameof(codeIndex),
                "Copy-protection code indexes run from 1 through 50.");
        }

        var entry = CodeEntries[codeIndex - 1];
        Span<char> answer = stackalloc char[entry.Letters];
        for (var letterIndex = 0;
             letterIndex < entry.Letters;
             letterIndex++)
        {
            var deltaIndex = entry.FirstLetter + letterIndex;
            var decoded = AnswerLetterDeltas[deltaIndex] +
                          70 +
                          entry.Letters;
            answer[letterIndex] = (char)decoded;
        }

        return new(
            entry.Word,
            entry.Entry,
            entry.Page,
            new string(answer));
    }
}
