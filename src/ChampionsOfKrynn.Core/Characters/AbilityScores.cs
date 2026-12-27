using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

public sealed class AbilityScores
{
    private readonly AbilityScore[] scores =
    [
        new(0, 0),
        new(0, 0),
        new(0, 0),
        new(0, 0),
        new(0, 0),
        new(0, 0),
    ];

    public AbilityScore this[Ability ability]
    {
        get => scores[(int)ability];
        set
        {
            if ((int)ability is < 0 or >= 6)
            {
                throw new ArgumentOutOfRangeException(nameof(ability));
            }

            scores[(int)ability] = value;
        }
    }

    public void CommitCurrentToBase()
    {
        for (var index = 0; index < scores.Length; index++)
        {
            scores[index] = scores[index].With(_w => {
                _w.Base = scores[index].Current;
             });
        }
    }
}
