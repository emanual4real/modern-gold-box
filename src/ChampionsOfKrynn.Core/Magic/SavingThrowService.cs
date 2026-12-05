using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SavingThrowService
{
    private readonly IRandom random;
    private readonly SavingThrowConditionService conditionEffects = new();

    public SavingThrowService(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public SavingThrowResult Roll(
        Character character,
        int saveType,
        int modifier = 0,
        Character? opposingCharacter = null,
        DamageElement element = DamageElement.None)
    {
        ArgumentNullException.ThrowIfNull(character);
        var roll = random.Next(1, 20);
        if (roll == 1)
        {
            return new(false, roll, roll);
        }

        if (roll == 20)
        {
            return new(true, roll, roll);
        }

        var adjusted = conditionEffects.Apply(
            character,
            roll,
            saveType,
            modifier,
            opposingCharacter,
            element);
        return new(
            adjusted >= character.SavingThrows.Get(saveType),
            roll,
            adjusted);
    }
}
