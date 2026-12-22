using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Engine;
using ModernGoldBox.Engine.Magic;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>What <see cref="CharacterMovement.Recalculate"/> works out.</summary>
/// <param name="Rate">What CharHlp.RecalcMovement returns and GDVars.movementRate holds: twice the movement, in half steps.</param>
/// <param name="Character">The character with <c>currentMovement</c> set, which the source sets as a side effect.</param>
public sealed record MovementResult(byte Rate, DeathKnightsCharacter Character);

/// <summary>charhlp.pas (DKK): TranslatedStrength, WeightAllowance, ArmorMoveAdjust, EncumbranceAdjust and RecalcMovement.</summary>
public static class CharacterMovement
{
    private const int StrengthIndex = 0;
    private const byte BodySlot = 2;
    private const int PlayerSide = 0;

    /// <summary>
    /// charhlp.pas:TranslatedStrength (lines 868-885): Strength on one scale: 0..17 as is; 18 by exceptional Strength
    /// (none 18, 1-50 19, 51-75 20, 76-90 21, 91-99 22, 100 23); 19..25 as 24..30.
    /// </summary>
    // SOURCE DEFECT: charhlp.pas:868-885 leaves the result undefined for a Strength above 25 and for an 18 with an
    // exceptional Strength above 100, since the case has no else; the function then returns whatever the register held.
    // C# has no such value, so those return 0, which WeightAllowance and the Strength adjustments treat as no bonus.
    public static byte TranslatedStrength(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var strength = character.Abilities[StrengthIndex].Current;
        return strength switch
        {
            <= 17 => strength,
            18 => character.ExceptionalStrength switch
            {
                0 => 18,
                <= 50 => 19,
                <= 75 => 20,
                <= 90 => 21,
                <= 99 => 22,
                100 => 23,
                _ => 0,
            },
            <= 25 => (byte)(strength + 5),
            _ => 0,
        };
    }

    /// <summary>charhlp.pas:WeightAllowance (lines 922-940).</summary>
    public static int WeightAllowance(DeathKnightsCharacter character) =>
        CarryingRules.WeightAllowance(TranslatedStrength(character));

    /// <summary>
    /// charhlp.pas:RecalcMovement (lines 786-809): the movement of a character. It starts at the base movement, takes the
    /// slowing of readied body armor (<see cref="CarryingRules.ArmorMovement"/>) and of the load past the allowance
    /// (<see cref="CarryingRules.EncumbranceMovement"/>), doubles for haste and for magic boots, halves for slowness,
    /// adds the party's movement modifier for the party's side, and doubles the result.
    /// </summary>
    /// <param name="partyMoveModifier">zone1^.modPartyMove (the byte at $7F72).</param>
    // The load is the character's stored encumbrance, which CharHlp.RecalcStats works out; that routine is not ported.
    // The source's arithmetic is on Bytes with range checks off, so doubling wraps at 256.
    public static MovementResult Recalculate(DeathKnightsCharacter character, BaseItemTable table, byte partyMoveModifier)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(table);
        var baseMovement = character.Combat.BaseMovement;
        var current = baseMovement;
        foreach (var item in character.Items)
        {
            if (item.Equipped && table[item.Type].Slot == BodySlot)
            {
                current = CarryingRules.ArmorMovement(baseMovement, item.Weight, item.Plus);
            }
        }

        current = CarryingRules.EncumbranceMovement(current, character.Encumbrance, WeightAllowance(character));
        unchecked
        {
            if (Has(character, EffectKind.Hasted))
            {
                current = (byte)(current * 2);
            }

            if (Has(character, EffectKind.Slowed))
            {
                current = (byte)(current / 2);
            }

            if (Has(character, EffectKind.MagicBoots))
            {
                current = (byte)(current * 2);
            }

            var rate = current;
            if (character.Combat.Side == PlayerSide)
            {
                rate = (byte)(rate + partyMoveModifier);
            }

            rate = (byte)(rate * 2);
            return new MovementResult(rate, character with { Combat = character.Combat with { CurrentMovement = current } });
        }
    }

    private static bool Has(DeathKnightsCharacter character, EffectKind kind) =>
        character.Effects.Any(e => e.Id == (byte)kind);
}
