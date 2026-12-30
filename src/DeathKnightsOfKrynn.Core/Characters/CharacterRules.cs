using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>charhlp.pas (DKK): the character rules with no screen: PercentileRoll, HasEffect, EnemyTeam, GetCasterLevel, CanLevelUp, RemoveSpell and AddItemCopy.</summary>
public static class CharacterRules
{
    private const byte StoredFireball = 78;
    private const byte FireballSpell = 47;
    private const int Cleric = 0;
    private const int Ranger = 4;
    private const int Mage = 5;
    private const int Knight = 7;

    /// <summary>charhlp.pas:PercentileRoll (13-): true when <paramref name="percent"/> is above Random(100).</summary>
    public static bool PercentileRoll(byte percent, IRandom random) => percent > random.Next(0, 99);

    /// <summary>charhlp.pas:HasEffect (179-): the creature's first node of the effect, or null.</summary>
    public static Effect? HasEffect(DeathKnightsCharacter character, byte effectId) =>
        character.Effects.FirstOrDefault(effect => effect.Id == effectId);

    /// <summary>charhlp.pas:EnemyTeam (1365-): the other side, 1 for the party's creatures, else 0.</summary>
    public static int EnemyTeam(DeathKnightsCharacter character) => character.Combat.Side == 0 ? 1 : 0;

    /// <summary>
    /// charhlp.pas:GetCasterLevel (1464-): the level the current character casts a spell at. 6 with no casting class (below knight 9 and
    /// ranger 8); by the spell's class: cleric or knight (the higher) for 0 and 2, ranger level less 7 for 1, mage (changed by the moon
    /// for a robed mage) or ranger for 3, 12 for 4. A Stored fireball makes Fireball 15, and an item makes anything but a class 4
    /// spell 6.
    /// </summary>
    /// <param name="moonPhase">The robe order's moon phase (zone0^.ecl[robeOrder + $4CF8]): 0 takes a level off a mage, 2 adds one above level 5.</param>
    // SOURCE DEFECT (C# requirement): charhlp.pas:1471-1496 leave the result unset for a spell class outside 0..4 or a spell outside the
    // table; it is 0 here.
    public static byte GetCasterLevel(DeathKnightsCharacter character, byte spell, byte moonPhase, bool usingItem)
    {
        var row = SpellTable.Get(spell);
        // The shared charhlp.pas rule (CoK 1457-1508, DKK 1464-1509); DKK's is the one both games follow. A spell outside the
        // table has no cast class (255), so only the no-casting-class level 6 applies.
        var result = (byte)Krynn.Core.Magic.CasterLevelRules.Calculate(
            character,
            (byte)(row?.CastClass ?? 255),
            new FuncRobeMoonSource(_ => moonPhase));

        if (spell == FireballSpell && HasEffect(character, StoredFireball) is not null)
        {
            result = 15;
        }

        if (usingItem && row is not { CastClass: 4 })
        {
            result = 6;
        }

        return result;
    }

    /// <summary>
    /// charhlp.pas:CanLevelUp (304-): whether some class below level 18 has the experience for its next level (more than 0) and is not
    /// at the race's level cap.
    /// </summary>
    // SOURCE DEFECT (C# requirement): the race table is array[0..6]; a monster race (7) reads past it and counts as capped here.
    public static bool CanLevelUp(DeathKnightsCharacter character)
    {
        return TrainingRules.HasEarnedLevel(
            character.Progression.ClassLevels,
            character.Progression.Experience,
            byte.MaxValue,
            (classId, level) => TrainingRules.RacialCapReached(character.Identity.Race, classId, level),
            (classId, level) => CharacterTraining.Needed(character, classId, level));
    }

    /// <summary>Whether a memorized spell is ready to cast.</summary>
    // DECIDED (user, 2026-12-27): a spell marked to be memorized at the next rest does not count, so Cast and Spells go once the last
    // ready spell is cast. combat.pas:376-381 and viewchar.pas:341-343 count it (memorized and $7F), and charhlp.pas:942-955 leaves
    // every spell cast so marked.
    public static bool HasReadySpell(DeathKnightsCharacter character) =>
        character.Spells is { } block && block.Memorized.Any(entry => !entry.Pending && entry.Spell > 0);

    /// <summary>
    /// charhlp.pas:RemoveSpell (111-): the first memorized copy of the spell (one not already used up) is marked used, as bit 7 does
    /// until a rest memorizes it again. Nothing without a spell block.
    /// </summary>
    public static void RemoveSpell(DeathKnightsCharacter character, byte spell)
    {
        if (character.Spells is not { } block)
        {
            return;
        }

        var memorized = block.Memorized.ToList();
        var first = memorized.Where(entry => entry.Spell == spell && !entry.Pending).OrderBy(entry => entry.Slot).FirstOrDefault();
        var index = first is null ? -1 : memorized.IndexOf(first);
        if (index < 0)
        {
            return;
        }

        memorized[index] = memorized[index].With(_w => { _w.Pending = true; });
        character.Spells = block.With(_w => { _w.Memorized = memorized; });
    }

    /// <summary>charhlp.pas:AddItemCopy (122-): a copy of the item at the end of the creature's items.</summary>
    public static void AddItemCopy(DeathKnightsCharacter character, Item item) =>
        character.Items = [.. character.Items, item.Clone()];
}
