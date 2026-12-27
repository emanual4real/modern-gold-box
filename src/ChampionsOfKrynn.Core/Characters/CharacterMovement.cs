using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

/// <summary>A character's movement as the player and the scripts see it.</summary>
// DECIDED (user, 2026-12-24, CH-3, CH-4): DKK's stored movement for CoK too (DKK charhlp.pas:786-809): it holds haste, slowness and
// magic boots. CoK's movementCur holds armor and load only (charhlp.pas:724-742); the port keeps that part in
// CharacterRuntimeState.CurrentMovement and applies the effects here, on every read.
// PORT DEFECT: DKK's stat recalculation also stores the zone's party modifier; the port adds it only to a round's movement.
public static class CharacterMovement
{
    public static byte Current(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return CombatMovementRules.WithEffects(
            character.Runtime.CurrentMovement ?? character.Progression.MovementBase,
            hasted: character.HasEffect(KnownEffectIds.Hasted),
            slowed: character.HasEffect(KnownEffectIds.Slowed),
            magicBoots: character.HasEffect(new(EffectKind.MagicBoots)));
    }
}
