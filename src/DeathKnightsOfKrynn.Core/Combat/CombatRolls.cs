using Krynn.Core.Characters;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The dice, saving throws and damage of Death Knights of Krynn
/// (fxengine.pas:RollDice, RollSavingThrow, AttackRollNoAttacker, lines
/// 587-675, and charhlp.pas:InflictDamage, lines 1323-1351). The dice are the
/// shared <see cref="DiceRoller"/>: DKK's RollDice is CoK's.
/// </summary>
// Unimplemented: the effect handlers the source runs inside a saving throw
// (condition 12: Protection from Evil, Shield, Resist Fire and Cold, Prayer,
// Cursed, Bark Skin and others) and inside an attack roll (condition 16:
// Invisible, Blinking, Magic Cloak and others), fxengine.pas:447-495. A throw
// or attack here uses the plain roll, so those spells and items do nothing yet.
// Also unimplemented: the combat state InflictDamage keeps while a fight is on
// (dying turns, team counts, initiative).
public sealed class CombatRolls(IRandom random)
{
    // charhlp.pas:PrintArmorClass shows 60 minus the stored armor class.
    private const int ArmorClassOffset = 60;

    private readonly DiceRoller dice = new(random);

    /// <summary>fxengine.pas:RollDice; the total is a byte, so it wraps above 255.</summary>
    public byte Roll(byte count, byte sides) => dice.Roll(count, sides);

    /// <summary>
    /// fxengine.pas:RollSavingThrow, lines 631-663. A natural 1 fails and a 20
    /// succeeds; Dancing makes the roll a 1. Otherwise the roll plus the
    /// character's save bonus and the modifier must reach the save of that type.
    /// </summary>
    /// <param name="saveEffects">
    /// The effects of condition 12 (SAVING_THROW): given the type of the save and the total so far, the total they leave.
    /// </param>
    /// <param name="robeMoonPhase">
    /// The byte of the moon table at $4B00 + $1F8 + robe order (0 and 2 are
    /// the phases that move a mage's roll), read only for a mage of a robe order.
    /// </param>
    public bool RollSavingThrow(
        DeathKnightsCharacter character,
        byte saveType,
        byte modifier,
        Func<byte, byte> robeMoonPhase,
        Func<byte, byte, byte>? saveEffects = null)
    {
        ArgumentNullException.ThrowIfNull(robeMoonPhase);
        return RollSavingThrow(character, saveType, modifier, new FuncRobeMoonSource(robeMoonPhase), saveEffects);
    }

    /// <inheritdoc cref="RollSavingThrow(DeathKnightsCharacter, byte, byte, Func{byte, byte}, Func{byte, byte, byte}?)"/>
    public bool RollSavingThrow(
        DeathKnightsCharacter character,
        byte saveType,
        byte modifier,
        IRobeMoonSource robeMoon,
        Func<byte, byte, byte>? saveEffects = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(robeMoon);
        var roll = (int)dice.Roll(1, 20);
        if (character.Effects.Any(e => e.Id == (byte)EffectKind.Dancing))
        {
            roll = 1;
        }
        if (roll == 1)
        {
            return false;
        }
        if (roll == 20)
        {
            return true;
        }

        var mage = character.Progression.ClassLevels[(int)CharacterClass.Mage] > 0;
        if (mage && character.Identity.RobeOrder > 0)
        {
            // The modifier is a byte, so lowering 0 gives 255, which the
            // ShortInt cast below reads as -1.
            switch (robeMoon.RobeMoonPhase(character.Identity.RobeOrder))
            {
                case 0:
                    modifier--;
                    break;
                case 2:
                    modifier++;
                    break;
            }
        }

        // SOURCE DEFECT: fxengine.pas:645 keeps the sum in a byte
        // (GDVars.currentSaveRoll), so a bonus below zero that outweighs the
        // roll wraps to a high number and passes. Kept.
        var total = unchecked((byte)(roll + character.Combat.SaveBonus + (sbyte)modifier));
        // fxengine.pas:654-655: GDVars.currentSaveType is set and the condition 12 effects change the total.
        if (saveEffects is not null)
        {
            total = saveEffects(saveType, total);
        }

        return SaveValue(character, saveType) <= total;
    }

    /// <summary>
    /// fxengine.pas:AttackRollNoAttacker, lines 587-600: a d20 where 1 misses
    /// and 20 counts as 100. It hits when the roll plus <paramref name="target"/>
    /// (60 minus the attack's THAC0) beats the defender's armor class.
    /// </summary>
    public bool AttackRollNoAttacker(DeathKnightsCharacter defender, byte target)
    {
        ArgumentNullException.ThrowIfNull(defender);
        var roll = (int)dice.Roll(1, 20);
        if (roll <= 1)
        {
            return false;
        }
        if (roll == 20)
        {
            roll = 100;
        }
        return roll + target > ArmorClassOffset - defender.Combat.FrontArmorClass;
    }

    /// <summary>
    /// charhlp.pas:InflictDamage, lines 1323-1351, outside combat. Damage of 10
    /// or more past the hit points kills, any less past them leaves the
    /// character dying, and exactly all of them leaves it unconscious. A
    /// character that is not up has no hit points and is out of play.
    /// </summary>
    public static DeathKnightsCharacter InflictDamage(DeathKnightsCharacter character, byte damage)
    {
        ArgumentNullException.ThrowIfNull(character);
        var hitPoints = character.HitPoints.Current;
        var overkill = 0;
        var remaining = 0;
        if (hitPoints >= damage)
        {
            remaining = hitPoints - damage;
        }
        else
        {
            overkill = damage - hitPoints;
        }

        var status = character.Status;
        if (overkill > 9 || (remaining == 0 && status == CreatureStatus.Animated))
        {
            status = CreatureStatus.Dead;
        }
        else if (overkill > 0)
        {
            status = CreatureStatus.Dying;
        }
        else if (remaining == 0)
        {
            status = CreatureStatus.Unconscious;
        }

        return status is CreatureStatus.Okay or CreatureStatus.Animated
            ? character with { Status = status, HitPoints = character.HitPoints with { Current = (byte)remaining } }
            : character with
            {
                Status = status,
                Enabled = false,
                HitPoints = character.HitPoints with { Current = 0 },
            };
    }

    // saves is [0..4]; the source's index can reach 7, which reads the fields
    // that follow it in the record: movement, highest level, undead level
    // (types.pas:132-210, offsets 47-49).
    // SOURCE DEFECT: fxengine.pas:658 indexes past the array for a save type of
    // 5 to 7; C# has no overlay, so the neighbouring fields are named.
    private static byte SaveValue(DeathKnightsCharacter character, byte saveType) => saveType switch
    {
        < 5 => character.Combat.SavingThrows[saveType],
        5 => character.Combat.BaseMovement,
        6 => (byte)character.Progression.HighestLevel,
        7 => (byte)character.Combat.LevelUndead,
        _ => 0,
    };
}
