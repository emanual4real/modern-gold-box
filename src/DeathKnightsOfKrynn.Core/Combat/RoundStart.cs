using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The parts of a creature's round start that need game state the port does not hold yet
/// (the arena positions of the creatures, the effects engine, the item tables).
/// </summary>
// The fight host (FightServices over FightAiServices) answers each member: CbtMap.ProbeDirection (cbtmap.pas:495-534), RecalcAttacksLeft
// (cbtacts.pas:565-598), the MOVE_ATTACK_RATE effects and CharHlp.RecalcMovement (charhlp.pas:786-809).
public interface IRoundStartServices
{
    /// <summary>ProbeDirection(creature, CENTER, ...): true when the creature stands in a stinking cloud.</summary>
    bool InStinkingCloud(RoundCreature creature);

    /// <summary>RecalcAttacksLeft: sets <see cref="RoundCreature.AttacksLeft1"/>.</summary>
    void RecalcAttacksLeft(RoundCreature creature);

    /// <summary>
    /// Triggers the MOVE_ATTACK_RATE effects of the creature on the given rate (GDVars.adjustedAttackRate) and
    /// returns the rate they leave.
    /// </summary>
    byte AdjustMoveAttackRate(RoundCreature creature, byte rate);

    /// <summary>CharHlp.RecalcMovement: the creature's movement for the round.</summary>
    byte RecalcMovement(RoundCreature creature);
}

/// <summary>cbtacts.pas (DKK): BeginRound (lines 269-300), AttacksFromRate (603-609), charhlp.pas:DexMissileAdjust.</summary>
public static class RoundStart
{
    /// <summary>charhlp.pas:852-866. The dexterity adjustment of a missile or an initiative roll.</summary>
    public static sbyte DexMissileAdjust(byte dexterity) => dexterity switch
    {
        <= 2 => -4,
        >= 3 and <= 5 => (sbyte)(dexterity - 6),
        >= 16 and <= 18 => (sbyte)(dexterity - 15),
        19 or 20 => 3,
        >= 21 and <= 23 => 4,
        24 or 25 => 5,
        _ => 0,
    };

    /// <summary>
    /// charhlp.pas:RecalcStats (CoK 750-765): the level used for sweeps: the highest Fighter, Paladin, Knight or Ranger level of a character who is
    /// not a monster, else 1. CoK's earlier-class test is not carried over (dual classing is removed).
    /// </summary>
    // DECIDED (user, 2026-12-23, Fix; CH-D2): CoK's formula (charhlp.pas:750-765) names Fighter, Knight and Ranger only; the user added Paladin, which
    // CoK is to get soon.
    public static byte AttackLevel(DeathKnightsCharacter character)
    {
        var levels = character.Progression.ClassLevels;
        const int Fighter = 2, Paladin = 3, Ranger = 4, Knight = 7;
        if ((levels[Fighter] > 0 || levels[Paladin] > 0 || levels[Knight] > 0 || levels[Ranger] > 0) && character.Identity.Race < Krynn.Core.Characters.Race.Monster)
        {
            return (byte)Math.Max(Math.Max(levels[Fighter], levels[Paladin]), Math.Max(levels[Knight], levels[Ranger]));
        }

        return 1;
    }

    /// <summary>cbtacts.pas:603-609. Attacks in a round from a rate: an odd round rounds half an attack up.</summary>
    public static byte AttacksFromRate(byte rate, int roundNumber)
    {
        var adjusted = (byte)rate;
        if (roundNumber % 2 != 0)
        {
            adjusted = unchecked((byte)(adjusted + 1));
        }

        return (byte)(adjusted / 2);
    }

    /// <summary>
    /// cbtacts.pas:269-300. Resets a creature's per-round state and rolls its initiative.
    /// </summary>
    /// <param name="surpriseMask">zone1^.surprise at the surprise index: bit 0 the party, bit 1 the monsters.</param>
    /// <param name="roundNumber">GDVars.roundNumber.</param>
    public static void BeginRound(
        RoundCreature creature,
        byte surpriseMask,
        int roundNumber,
        DiceRoller dice,
        IRoundStartServices services)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(dice);
        ArgumentNullException.ThrowIfNull(services);
        var character = creature.Character;
        creature.SpellCast = 0;
        creature.CanCast = !services.InStinkingCloud(creature);
        creature.CanUseItem = true;
        creature.Attacked = false;
        creature.AttackForm = 2;
        services.RecalcAttacksLeft(creature);
        // DECIDED (user, 2026-12-23, Fix; CH-D2): CoK cbtacts.pas:227 sets the sweep budget to the attack level each turn; DKK's source never does.
        creature.SweepTargets = AttackLevel(character);
        // GDVars.adjustedAttackRate starts at attackRate2 and the MOVE_ATTACK_RATE effects may change it.
        var adjustedRate = services.AdjustMoveAttackRate(creature, character.Combat.SecondaryAttackRate);
        creature.AttacksLeft2 = AttacksFromRate(adjustedRate, roundNumber);
        if (character.Enabled)
        {
            var dexterity = character.Abilities[(int)AbilityIndex.Dexterity].Current;
            var initiative = dice.Roll(1, 6) + DexMissileAdjust(dexterity);
            if (initiative < 1)
            {
                initiative = 1;
            }

            if ((surpriseMask & (character.Combat.Side + 1)) != 0)
            {
                initiative -= 6;
            }

            // Any value outside 0..20 becomes 0.
            creature.Initiative = initiative is < 0 or > 20 ? (sbyte)0 : (sbyte)initiative;
        }
        else
        {
            creature.Initiative = 0;
        }

        creature.Movement = services.RecalcMovement(creature);
    }
}

/// <summary>The order of the ability scores in a character (C_Stat).</summary>
public enum AbilityIndex
{
    Strength = 0,
    Intelligence = 1,
    Wisdom = 2,
    Dexterity = 3,
    Constitution = 4,
    Charisma = 5,
}
