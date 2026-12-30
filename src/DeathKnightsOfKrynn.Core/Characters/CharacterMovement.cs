using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>charhlp.pas (DKK): TranslatedStrength, WeightAllowance, ArmorMoveAdjust, EncumbranceAdjust and RecalcMovement.</summary>
public static class CharacterMovement
{
    private const int StrengthIndex = 0;
    private const byte BodySlot = 2;

    /// <summary>charhlp.pas:TranslatedStrength (lines 868-885), shared: <see cref="StrengthRules.Translated"/>.</summary>
    public static byte TranslatedStrength(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return StrengthRules.Translated(character.Abilities[StrengthIndex].Current, character.ExceptionalStrength);
    }

    /// <summary>charhlp.pas:WeightAllowance (lines 922-940).</summary>
    public static int WeightAllowance(DeathKnightsCharacter character) =>
        CarryingRules.WeightAllowance(TranslatedStrength(character));

    /// <summary>The most the character may carry.</summary>
    public static int Capacity(DeathKnightsCharacter character) => CarryingRules.Capacity(TranslatedStrength(character));

    /// <summary>
    /// charhlp.pas:RecalcMovement (lines 786-809): the movement of a character. It starts at the base movement, takes the
    /// slowing of readied body armor (<see cref="CarryingRules.ArmorMovement"/>) and of the load past the allowance
    /// (<see cref="CarryingRules.EncumbranceMovement"/>), doubles for haste and for magic boots, halves for slowness,
    /// adds the party's movement modifier for the party's side, and doubles the result.
    /// </summary>
    /// <param name="partyMoveModifier">zone1^.modPartyMove (the byte at $7F72).</param>
    // The load is the character's stored encumbrance, which CharHlp.RecalcStats works out; that routine is not ported.
    // DECIDED (user, 2026-12-24, CH-2): the source's Byte arithmetic wraps; the port stops at 255 (CombatMovementRules).
    /// <returns>What CharHlp.RecalcMovement returns and GDVars.movementRate holds: twice the movement, in half steps. The character's <c>currentMovement</c> is set, as the source does as a side effect.</returns>
    public static byte Recalculate(DeathKnightsCharacter character, BaseItemTable table, byte partyMoveModifier)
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
        character.Combat.CurrentMovement = CombatMovementRules.WithEffects(
            current,
            hasted: Has(character, EffectKind.Hasted),
            slowed: Has(character, EffectKind.Slowed),
            magicBoots: Has(character, EffectKind.MagicBoots));
        return CombatMovementRules.HalfSteps(
            character.Combat.CurrentMovement,
            (CombatSide)character.Combat.Side,
            partyMoveModifier);
    }

    private static bool Has(DeathKnightsCharacter character, EffectKind kind) =>
        character.Effects.Any(e => e.Id == (byte)kind);
}
