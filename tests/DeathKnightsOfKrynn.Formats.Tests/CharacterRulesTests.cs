using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from charhlp.pas (DKK): PercentileRoll 13, RemoveSpell 111-, AddItemCopy 122-, HasEffect 179-, EnemyTeam 1365-,
// CountTeams 1373-, GetCasterLevel 1464-, CanLevelUp 304-; gdconsts.pas racialLevelCaps and classProgression; c_spell.pas, c_effect.pas.
public sealed class CharacterRulesTests
{
    private static DeathKnightsCharacter Character(sbyte[] levels, int experience = 0, Race race = Race.Human, byte robeOrder = 0)
    {
        var character = ResistanceEffectTests.Creature(0, 5).Character;
        return character.With(_w => {
            _w.Identity = character.Identity.With(_w => { _w.Race = race; _w.RobeOrder = robeOrder; _w.KnightOrder = 1; _w.Deity = 0; });
            _w.Progression = character.Progression.With(_w => { _w.ClassLevels = levels; _w.Experience = experience; });
         });
    }

    private static byte FirstSpell(sbyte castClass) =>
        Enumerable.Range(1, SpellTable.Count).Select(id => (byte)id).First(id => SpellTable.Get(id)!.Value.CastClass == castClass);

    [Theory]
    [InlineData(50, 49, true)]
    [InlineData(50, 50, false)]
    [InlineData(0, 0, false)]
    [InlineData(100, 99, true)]
    public void APercentileRollSucceedsWhenThePercentIsAboveTheDraw(int percent, int draw, bool expected)
    {
        Assert.Equal(expected, CharacterRules.PercentileRoll((byte)percent, new CombatRollsTests.Scripted([draw])));
    }

    [Fact]
    public void HasEffectFindsTheFirstNode()
    {
        var character = Character([0, 0, 5, 0, 0, 0, 0, 0]).With(_w => { _w.Effects = [new Effect(5, 1, 1, 0), new Effect(9, 2, 2, 0), new Effect(9, 3, 3, 0)]; });

        Assert.Equal(2, CharacterRules.HasEffect(character, 9)!.Duration);
        Assert.Null(CharacterRules.HasEffect(character, 10));
    }

    [Fact]
    public void TheEnemyTeamIsTheOtherSide()
    {
        var party = Character([0, 0, 5, 0, 0, 0, 0, 0]);
        Assert.Equal(1, CharacterRules.EnemyTeam(party));
        Assert.Equal(0, CharacterRules.EnemyTeam(party.With(_w => { _w.Combat = party.Combat.With(_w => { _w.Side = 1; }); })));
    }

    [Fact]
    public void ACreatureWithNoCastingClassCastsAtSix()
    {
        Assert.Equal(6, CharacterRules.GetCasterLevel(Character([0, 0, 9, 0, 0, 0, 0, 8]), FirstSpell(3), 1, false));
    }

    [Fact]
    public void AMageCastsAtItsLevelChangedByTheMoonOfItsRobe()
    {
        var spell = FirstSpell(3);
        var mage = Character([0, 0, 0, 0, 0, 8, 0, 0], robeOrder: 1);
        Assert.Equal(8, CharacterRules.GetCasterLevel(mage, spell, 1, false));
        Assert.Equal(7, CharacterRules.GetCasterLevel(mage, spell, 0, false));
        Assert.Equal(9, CharacterRules.GetCasterLevel(mage, spell, 2, false));
        // moon 2 adds a level only above mage level 5
        Assert.Equal(5, CharacterRules.GetCasterLevel(mage.With(_w => { _w.Progression = mage.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 0, 0, 5, 0, 0]; }); }), spell, 2, false));
        Assert.Equal(8, CharacterRules.GetCasterLevel(mage.With(_w => { _w.Identity = mage.Identity.With(_w => { _w.RobeOrder = 0; }); }), spell, 0, false));
    }

    [Fact]
    public void AClericOrKnightCastsAtTheHigherOfTheTwo()
    {
        var cleric = Character([6, 0, 0, 0, 0, 0, 0, 9]);
        Assert.Equal(9, CharacterRules.GetCasterLevel(cleric, FirstSpell(0), 1, false));
        Assert.Equal(9, CharacterRules.GetCasterLevel(cleric, FirstSpell(2), 1, false));
    }

    [Fact]
    public void ARangerCastsDruidSpellsAtItsLevelLessSeven()
    {
        var spell = FirstSpell(1);
        Assert.Equal(3, CharacterRules.GetCasterLevel(Character([1, 0, 0, 0, 10, 0, 0, 0]), spell, 1, false));
        Assert.Equal(0, CharacterRules.GetCasterLevel(Character([1, 0, 0, 0, 5, 0, 0, 0]), spell, 1, false));
    }

    [Fact]
    public void AStoredFireballAndAnItemChangeTheLevel()
    {
        var mage = Character([0, 0, 0, 0, 0, 8, 0, 0]).With(_w => { _w.Effects = [new Effect(78, 5, 0, 0)]; });
        Assert.Equal(15, CharacterRules.GetCasterLevel(mage, 47, 1, false));
        Assert.Equal(0, CharacterRules.GetCasterLevel(mage, FirstSpell(0), 1, false)); // a cleric spell: cleric and knight levels are 0
        Assert.Equal(6, CharacterRules.GetCasterLevel(mage, 47, 1, true)); // an item: 6, even over the fireball
        var breath = Enumerable.Range(1, SpellTable.Count).Select(id => (byte)id).FirstOrDefault(id => SpellTable.Get(id)!.Value.CastClass == 4);
        if (breath != 0)
        {
            Assert.Equal(12, CharacterRules.GetCasterLevel(mage, breath, 1, true));
        }
    }

    [Fact]
    public void ALevelUpNeedsTheExperienceAndRoomUnderTheRacialCap()
    {
        // Human fighter level 5: next level 6 needs experience[6] of row 2; the human cap for fighters is 14.
        var needed = ClassTables.ClassProgression[2].Experience[4];
        var fighter = Character([0, 0, 5, 0, 0, 0, 0, 0], needed);
        Assert.True(CharacterRules.CanLevelUp(fighter));
        Assert.False(CharacterRules.CanLevelUp(fighter.With(_w => { _w.Progression = fighter.Progression.With(_w => { _w.Experience = needed - 1; }); })));
        var capped = Character([0, 0, 14, 0, 0, 0, 0, 0], 100_000_000);
        Assert.False(CharacterRules.CanLevelUp(capped));
        var dwarfMage = Character([0, 0, 0, 0, 0, 14, 0, 0], 100_000_000, Race.Kender);
        Assert.False(CharacterRules.CanLevelUp(dwarfMage)); // Kender cap for mages is 0
        Assert.False(CharacterRules.CanLevelUp(Character([0, 0, 0, 0, 0, 0, 0, 0], 100_000_000)));
    }

    [Fact]
    public void RemoveSpellMarksTheFirstUnusedCopyUsed()
    {
        var block = new SpellBlock(
            [new MemorizedSpell(0, 3, true), new MemorizedSpell(1, 3, false), new MemorizedSpell(2, 3, false), new MemorizedSpell(3, 5, false)],
            new byte[SpellBlock.SpellCount], [.. Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<byte>)new byte[8])]);
        var character = Character([0, 0, 0, 0, 0, 3, 0, 0]).With(_w => { _w.Spells = block; });

        CharacterRules.RemoveSpell(character, 3);

        Assert.Equal([true, true, false, false], character.Spells!.Memorized.Select(entry => entry.Pending));
        var before = character.Spells;
        CharacterRules.RemoveSpell(character, 9);
        Assert.Equal(before.Memorized.Select(entry => entry.Pending), character.Spells!.Memorized.Select(entry => entry.Pending));
        var none = character.With(_w => { _w.Spells = null; });
        CharacterRules.RemoveSpell(none, 3);
        Assert.Null(none.Spells);
    }

    [Fact]
    public void AddItemCopyAppendsACopy()
    {
        var character = Character([0, 0, 5, 0, 0, 0, 0, 0]).With(_w => { _w.Items = [ResistanceEffectTests.Held(1)]; });
        var item = ResistanceEffectTests.Held(2);

        CharacterRules.AddItemCopy(character, item);

        Assert.Equal([1, 2], character.Items.Select(i => i.Type));
        AssertValue.Equal(item, character.Items[1]);
        Assert.NotSame(item, character.Items[1]);
    }

    [Fact]
    public void TheServicesUseTheCurrentCharactersLevel()
    {
        var caster = ResistanceEffectTests.Creature(0, 5);
        caster.Character = Character([0, 0, 0, 0, 0, 8, 0, 0], robeOrder: 0);
        var engine = ResistanceEffectTests.Engine(false, 1, caster);
        engine.State.CurrentCreature = caster;

        Assert.Equal(8, engine.Services.CasterLevel(FirstSpell(3)));
        engine.State.UsingItem = true;
        Assert.Equal(6, engine.Services.CasterLevel(FirstSpell(3)));
    }
}
