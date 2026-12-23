using Krynn.Core.Characters;
using Krynn.Core.Knights;
using Krynn.Core.Deities;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// cbtacts.pas (DKK): turning undead (CombatTurnUndead 681, FindTurnUndeadTarget 747), the sweep attack on level-0 enemies (SweepAttack
/// 611) and knights' leadership (UseLeadership, LeadershipRoll 2188).
/// </summary>
/// <param name="finder">Finds the creatures in range.</param>
/// <param name="attacks">Makes the sweep's attacks.</param>
/// <param name="random">The random numbers.</param>
// Unimplemented: the messages ("Nothing happens"), the map centering and the leadership
// window (Border.DrawWindowFrame, TextRend.DisplayMessageWindow); the second is returned to the caller to show.
public sealed class CombatSpecialActions(TargetFinder finder, AttackResolver attacks, IRandom random)
{
    // gdconsts.pas:240 turnUndeadTable [1..13, 0..10]: the d20 a column of the turning table needs, 99 for never, negative to destroy.
    private static readonly sbyte[][] TurnUndeadTable =
    [
        [99, 10, 7, 4, 1, 1, 0, 0, -1, -1, -1], [99, 13, 10, 7, 1, 1, 0, 0, 0, -1, -1], [99, 16, 13, 10, 4, 1, 1, 0, 0, 0, -1],
        [99, 19, 16, 13, 7, 4, 1, 1, 0, 0, -1], [99, 20, 19, 16, 10, 7, 4, 1, 1, 0, 0], [99, 99, 20, 19, 13, 10, 7, 4, 1, 1, 0],
        [99, 99, 99, 20, 16, 13, 10, 7, 4, 1, 0], [99, 99, 99, 99, 20, 16, 13, 10, 7, 4, 1], [99, 99, 99, 99, 99, 20, 16, 13, 10, 7, 1],
        [99, 99, 99, 99, 99, 99, 20, 16, 13, 10, 4], [99, 99, 99, 99, 99, 99, 99, 20, 16, 13, 10],
        [99, 99, 99, 99, 99, 99, 99, 99, 19, 16, 10], [99, 99, 99, 99, 99, 99, 99, 99, 20, 19, 13],
    ];

    private const int Cleric = 0;
    private const int Paladin = 3;
    private const int Knight = 7;
    private const int Intelligence = 1;
    private const int Charisma = 5;

    private readonly DiceRoller dice = new(random);

    /// <summary>zone0^.columnOffset: columns the zone takes off the turning table's column.</summary>
    public byte ColumnOffset { get; set; }

    /// <summary>FxEngine.PutOutOfPlayWithStatus: takes a turned creature out of the fight (it runs).</summary>
    public Action<RoundCreature, CreatureStatus>? PutOutOfPlay { get; set; }

    /// <summary>CbtMap.CreatureDowned: a destroyed creature falls.</summary>
    public Action<RoundCreature>? CreatureDowned { get; set; }

    /// <summary>CharHlp.PrintCreatureMessage (creature and text, with the pause after it) or, with no creature, PrintBottomLine.</summary>
    public Action<RoundCreature?, string, bool>? Message { get; set; }

    /// <summary>CharHlp.CountTeams.</summary>
    public Action? CountTeams { get; set; }

    /// <summary>GDVars.attackDone: whether the last attack ended the turn (set by the sweep's attacks and by turning undead).</summary>
    public bool AttackDone { get; private set; }

    /// <summary>
    /// cbtacts.pas:FindTurnUndeadTarget: the highest-level unturned undead (not panicked, its undead level above 0) at or below
    /// <paramref name="levelCap"/>, in any range; of equal levels the earlier is kept. The cap becomes the level found, or 0.
    /// </summary>
    public RoundCreature? FindTurnUndeadTarget(RoundCreature creature, ref sbyte levelCap)
    {
        sbyte best = 0;
        RoundCreature? target = null;
        finder.CountTargets(creature, 255, false);
        foreach (var candidate in finder.TargetIndices)
        {
            if (candidate is { Panicked: false } && candidate.Character.Combat.LevelUndead > 0
                && candidate.Character.Combat.LevelUndead > best && candidate.Character.Combat.LevelUndead <= levelCap)
            {
                best = candidate.Character.Combat.LevelUndead;
                target = candidate;
            }
        }

        levelCap = best;
        return target;
    }

    /// <summary>
    /// cbtacts.pas:CombatTurnUndead: a d20 against the turning table, in the column of the cleric level (or the paladin level less 2, 2
    /// more for deity 2, levels over 8 folded into columns 9 and 10, less the zone's column offset). The highest undead in sight is tried
    /// first: one the roll beats is turned (runs away) or, on a negative entry, destroyed; the first success sets how many are affected
    /// (d12, or d6 + 6 when destroying), and at least 6 destroyed are guaranteed. One it fails lowers the level tried. The turn ends.
    /// </summary>
    /// <returns>Whether any undead was turned or destroyed.</returns>
    public bool CombatTurnUndead(RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        // cbtacts.pas:693-695: "turns undead..." and the text delay.
        Message?.Invoke(creature, "turns undead...", true);
        creature.TurnAttempts++;
        var levels = creature.Character.Progression.ClassLevels;
        var turnedAny = false;
        sbyte levelCap = 13;
        var minimumLeft = 6;
        var roll = dice.Roll(1, 20);
        int column = levels[Cleric];
        if (levels[Paladin] - 2 > column)
        {
            column = levels[Paladin] - 2;
        }

        if (DeityRules.TurnsUndeadBetter(creature.Character.Identity.Deity))
        {
            column += 2;
        }

        if (column > 8)
        {
            column = column < 14 ? 9 : 10;
        }

        column = ColumnOffset > column ? 0 : column - ColumnOffset;
        var affectedLeft = 255;
        while (true)
        {
            var target = FindTurnUndeadTarget(creature, ref levelCap);
            if (target is null || affectedLeft <= 0)
            {
                break;
            }

            int needed = TurnUndeadTable[target.Character.Combat.LevelUndead - 1][column];
            if (affectedLeft == 255)
            {
                affectedLeft = needed < 0 ? dice.Roll(1, 6) + 6 : dice.Roll(1, 12);
            }

            if (roll >= Math.Abs(needed))
            {
                turnedAny = true;
                if (needed > 0)
                {
                    // fxengine.pas:710: PutOutOfPlayWithStatus prints the message and pauses.
                    if (target.Character.Enabled)
                    {
                        Message?.Invoke(target, "is turned", true);
                    }
                    PutOutOfPlay?.Invoke(target, CreatureStatus.Running);
                }
                else
                {
                    Message?.Invoke(target, "is destroyed", false);
                    CreatureDowned?.Invoke(target);
                    target.Character.Status = CreatureStatus.Gone;
                    target.Character.Enabled = false;
                }

                if (minimumLeft > 0)
                {
                    minimumLeft--;
                }

                affectedLeft--;
                if (affectedLeft == 0 && minimumLeft > 0 && needed < 0)
                {
                    affectedLeft++;
                }
            }
            else
            {
                levelCap--;
            }
        }

        if (!turnedAny)
        {
            Message?.Invoke(null, "nothing happens", false);
        }
        CountTeams?.Invoke();
        AttackDone = CombatAi.EndActions(creature);
        return turnedAny;
    }

    /// <summary>
    /// cbtacts.pas:SweepAttack: against an adjacent level-0 enemy, when the attacker's sweep budget exceeds its attacks left and more
    /// level-0 enemies stand next to it than it has attacks left, it makes one attack on each of up to its budget of them, the chosen foe first.
    /// </summary>
    // DECIDED (user, 2026-12-23, Fix; CH-D2): cbtacts.pas:620 compares the attacks left with a sweep budget that DKK's source never sets above 0; the budget is
    // now set at the start of the turn as in CoK (see RoundCreature.SweepTargets).
    public bool SweepAttack(RoundCreature character, RoundCreature foe)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(foe);
        if (character.AttacksLeft1 >= character.SweepTargets || foe.Character.Progression.HighestLevel != 0
            || finder.Distance(character, foe) != 1)
        {
            return false;
        }

        var count = finder.CountTargets(character, 1, false);
        var list = finder.TargetIndices.ToList();
        var sourceIndex = 0;
        var available = 0;
        for (var index = 0; index < count; index++)
        {
            if (ReferenceEquals(list[index], foe))
            {
                sourceIndex = index;
            }

            if (list[index]!.Character.Progression.HighestLevel == 0)
            {
                available++;
            }
        }

        if (available <= character.AttacksLeft1)
        {
            return false;
        }

        available = Math.Min(available, character.SweepTargets);
        Message?.Invoke(character, "sweeps", true); // cbtacts.pas:633 GDConsts.sweepsText
        if (!ReferenceEquals(list[0], foe))
        {
            list[sourceIndex] = list[0];
            list[0] = foe;
        }

        for (var index = 0; index < count; index++)
        {
            if (available > 0 && list[index]!.Character.Progression.HighestLevel == 0)
            {
                var target = list[index]!;
                AttackResolver.NoteAttackDirection(character, target);
                character.AttacksLeft1 = 1;
                AttackDone = attacks.MakeAttack(character, target, false, null);
                available--;
            }
        }

        return true;
    }

    /// <summary>
    /// cbtacts.pas:LeadershipRoll: true when d100 is under the base of the knight's order (1 to 3: 20, 40, 80) plus 5 a point of Charisma
    /// over 13.
    /// </summary>
    // SOURCE DEFECT: cbtacts.pas:2193-2197 leave the base unset for a knight order outside 1 to 3; the Pascal reads whatever the stack held
    // (C# requires a value, 0).
    public bool LeadershipRoll(RoundCreature knight)
    {
        ArgumentNullException.ThrowIfNull(knight);
        var baseValue = KnightRules.LeadershipBase(knight.Character.Identity.KnightOrder);
        var charisma = knight.Character.Abilities[Charisma].Current;
        var bonus = charisma > 13 ? (charisma - 13) * 5 : 0;
        return baseValue + bonus > dice.Roll(1, 100);
    }

    /// <summary>
    /// cbtacts.pas:UseLeadership: as a fight starts, the party's NPCs and all monsters go on quick fight; then each conscious knight of the
    /// party that is not an NPC may lead each NPC on quick fight with Intelligence above 3, taking it off computer control when
    /// <see cref="LeadershipRoll"/> succeeds. Returns the (leader, led) pairs, the first of which the screen announces.
    /// </summary>
    public IReadOnlyList<(RoundCreature Leader, RoundCreature Led)> UseLeadership(IReadOnlyList<RoundCreature> creatures)
    {
        ArgumentNullException.ThrowIfNull(creatures);
        var led = new List<(RoundCreature, RoundCreature)>();
        foreach (var candidate in creatures)
        {
            SetQuickFight(candidate, candidate.Character.Combat.Side == 0 ? (byte)(candidate.Character.Identity.Npc > 0x7F ? 1 : 0) : (byte)1);
        }

        foreach (var leader in creatures)
        {
            if (leader.Character.Combat.Side != 0 || leader.Character.Identity.Npc > 0x7F
                || leader.Character.Progression.ClassLevels[Knight] <= 0 || leader.Character.Status != CreatureStatus.Okay)
            {
                continue;
            }

            foreach (var candidate in creatures)
            {
                if (candidate.Character.Combat.Side == 0 && candidate.Character.Identity.Npc > 0x7F
                    && candidate.Character.Combat.QuickFight != 0 && candidate.Character.Status == CreatureStatus.Okay
                    && candidate.Character.Abilities[Intelligence].Current > 3 && LeadershipRoll(leader))
                {
                    led.Add((leader, candidate));
                    SetQuickFight(candidate, 0);
                }
            }
        }

        return led;
    }

    private static void SetQuickFight(RoundCreature creature, byte value) =>
        creature.Character.Combat.QuickFight = value;
}
