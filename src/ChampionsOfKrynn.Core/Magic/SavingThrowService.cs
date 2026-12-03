using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SavingThrowService
{
    private readonly IRandom random;
    private readonly EffectModifierService effects = new();

    public SavingThrowService(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public SavingThrowResult Roll(
        Character character,
        int saveType,
        sbyte modifier = 0,
        Character? opposingCharacter = null)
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

        // Effect 99 replaces saveRoll with 100 for save type 0.
        var adjusted = character.HasEffect(KnownEffectIds.ImmuneParalysisPoison) &&
            saveType == 0
            ? 100
            : unchecked((byte)(roll +
                character.SavingThrows.Bonus +
                modifier +
                effects.GetModifier(
                    character,
                    EffectModifierKind.SavingThrow,
                    saveType,
                    opposingCharacter)));
        return new(
            adjusted >= character.SavingThrows.Get(saveType),
            roll,
            adjusted);
    }
}
