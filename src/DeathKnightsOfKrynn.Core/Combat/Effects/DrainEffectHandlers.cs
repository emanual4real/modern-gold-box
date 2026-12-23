using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>Drain one (67) and Drain two (68): a hit drains levels from the target (effhndlr.pas:1253-1380).</summary>
// Unimplemented: the "drained", "drained to death" and "collapses" messages and the pause (CharHlp.PrintCreatureMessage,
// TextRend.PauseOnly, and KillCreature's text).
internal static class DrainEffectHandlers
{
    private const byte DrainOne = 67;
    private const byte DrainTwo = 68;
    private const byte Mage = 5;

    public static void Register(EffectEngine engine)
    {
        engine.Register(DrainOne, (e, call) => DrainLevels(e, call.Creature.Target, 1));
        engine.Register(DrainTwo, (e, call) => DrainLevels(e, call.Creature.Target, 2));
    }

    /// <summary>
    /// EffHndlr.DrainLevels (1253-1370): for each level, the highest class (on a tie the one with more experience for its level)
    /// loses a level; the experience falls to halfway into the level below, the hit points and class figures follow, and the
    /// spells beyond the slots are forgotten. A creature left with no levels or no maximum hit points is gone; one with no hit
    /// points collapses.
    /// </summary>
    // SOURCE DEFECT (C# requirement): effhndlr.pas:1315,1331-1332 reads the tables for a class at level 0 (nothing to drain,
    // GDConsts.classProgression[..].experience[-1]) and effhndlr.pas:1296 compares experience for level 1 (below the table's
    // first entry, 2). A pass finding no level above 0 does nothing here, and the experience of level 1 reads as 0.
    internal static void DrainLevels(EffectEngine engine, RoundCreature? target, byte count)
    {
        if (target is null)
        {
            return;
        }

        engine.Messages.CreatureMessage(target, CombatMessageText.Drained, false);
        engine.Messages.Pause();
        var bestIndex = 0;
        for (var pass = 1; pass <= count; pass++)
        {
            var character = target.Character;
            var levels = character.Progression.ClassLevels.ToArray();
            var old = character.Progression.OldClassLevels.ToArray();
            byte activeCount = 0;
            var bestLevel = 0;
            for (var index = 0; index < 8; index++)
            {
                int candidate = levels[index];
                if (candidate > 0 || old[index] > 0)
                {
                    activeCount++;
                }

                if (candidate > bestLevel)
                {
                    bestLevel = candidate;
                    bestIndex = index;
                }
                else if (candidate == bestLevel && bestLevel != 0)
                {
                    var best = ClassCalculator.ClassSuborderIndex(character, (byte)bestIndex);
                    var current = ClassCalculator.ClassSuborderIndex(character, (byte)index);
                    if (Experience(current, candidate) > Experience(best, bestLevel))
                    {
                        bestLevel = candidate;
                        bestIndex = index;
                    }
                }
            }

            if (bestLevel < 1)
            {
                break;
            }

            if (old[bestIndex] <= levels[bestIndex])
            {
                old[bestIndex] = levels[bestIndex];
            }

            var progression = character.Progression;
            var oldExperience = progression.OldExperience <= progression.Experience ? progression.Experience : progression.OldExperience;
            var hit = character.HitPoints;
            if (hit.OldMaximum <= hit.Maximum)
            {
                hit = hit.With(_w => { _w.OldMaximum = hit.Maximum; });
            }

            var bestClass = ClassCalculator.ClassSuborderIndex(character, (byte)bestIndex);
            var (lower, upper) = bestLevel switch
            {
                1 => (0, 0),
                2 => (0, Experience(bestClass, bestLevel)),
                _ => (Experience(bestClass, bestLevel - 1), Experience(bestClass, bestLevel)),
            };
            levels[bestIndex] = (sbyte)(levels[bestIndex] - 1);
            character.HitPoints = hit;
            character.Progression = progression.With(_w => {
                _w.ClassLevels = levels;
                _w.OldClassLevels = old;
                _w.OldExperience = oldExperience;
                _w.Experience = lower + (upper - lower) / 2;
             });
            ClassCalculator.AdjustLevelHitPoints(character, ClassTables.TrainingClassBits[bestIndex], activeCount, false, engine.Roll);
            ClassCalculator.RecalcClassStats(character, engine.Services.ItemTable);
            ForgetExcessSpells(character, engine.Services.RobeMoonPhase(character.Identity.RobeOrder));
        }

        var final = target.Character;
        var anyLevels = final.Progression.ClassLevels.Any(level => level > 0);
        if (!anyLevels || final.HitPoints.Maximum == 0)
        {
            engine.KillCreature(target, CreatureStatus.Gone, CombatMessageText.DrainDeath);
        }
        else if (final.HitPoints.Current == 0)
        {
            engine.KillCreature(target, CreatureStatus.Unconscious, CombatMessageText.DrainCollapse);
        }
    }

    // GDConsts.classProgression[row].experience[level] (levels 2..18).
    private static int Experience(int row, int level) =>
        level is >= 2 and <= 18 ? ClassTables.ClassProgression[row].Experience[level - 2] : 0;

    // EffHndlr.DrainLevels' ForgetExcessSpells (1269-1311): memorized spells beyond the slots of their class and level are
    // forgotten, a mage keeping its moon bonus's worth; spells awaiting a rest come after the others.
    // SOURCE DEFECT (C# requirement): effhndlr.pas:1275 leaves moonBonus unset for a character with no mage levels; it is 0 here.
    // A spell with a class outside 0..3 (the counts array has no row) or no table row is left alone.
    private static void ForgetExcessSpells(DeathKnightsCharacter character, byte moonPhase)
    {
        if (character.Spells is not { } block)
        {
            return;
        }

        var counts = new int[4, 9];
        var moonBonus = character.Progression.ClassLevels[Mage] > 0 ? (moonPhase is 1 or 2 ? moonPhase : 0) : 0;
        var forgotten = new HashSet<int>();
        bool Counted(MemorizedSpell spell, out SpellInfo row)
        {
            row = SpellTable.Get(spell.Spell) ?? default;
            return SpellTable.Get(spell.Spell) is not null && row.CastClass is >= 0 and <= 3 && row.Level is >= 1 and <= 8;
        }

        byte Slots(SpellInfo row) => block.Slots[row.CastClass][row.Level - 1];

        foreach (var spell in block.Memorized.Where(spell => !spell.Pending && spell.Spell > 0).OrderBy(spell => spell.Slot))
        {
            if (!Counted(spell, out var row))
            {
                continue;
            }

            if (counts[row.CastClass, row.Level] >= Slots(row))
            {
                if (Slots(row) == 0 || moonBonus == 0 || row.CastClass != 3)
                {
                    forgotten.Add(spell.Slot);
                }
                else
                {
                    moonBonus--;
                }
            }
            else
            {
                counts[row.CastClass, row.Level]++;
            }
        }

        foreach (var spell in block.Memorized.Where(spell => spell.Pending).OrderBy(spell => spell.Slot))
        {
            if (!Counted(spell, out var row))
            {
                continue;
            }

            if (counts[row.CastClass, row.Level] >= Slots(row))
            {
                forgotten.Add(spell.Slot);
            }
            else
            {
                counts[row.CastClass, row.Level]++;
            }
        }

        character.Spells = block.With(_w => { _w.Memorized = [.. block.Memorized.Where(spell => !forgotten.Contains(spell.Slot))]; });
    }
}
