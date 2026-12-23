using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from chargen.pas (DKK) CreateCharacterMenu 259-: the race and class steps 299-433, the deity 437-503, the alignment 504-549,
// the age 550-575, and the rolled abilities, hit points and training 577-762 with TrainingMenu 1646-1816 in its automatic form.
public sealed class CharacterCreationTests
{
    private sealed class Fixed(bool high) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => high ? maximumInclusive : minimumInclusive;
    }

    private sealed class Constant(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private static readonly IRandom Low = new Fixed(false);
    private static readonly IRandom High = new Fixed(true);

    private static DeathKnightsCharacter Made(Race race, byte classId, byte deity = 1, byte alignment = 0)
    {
        var character = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), race), classId);
        var allowed = CharacterCreation.SetDeity(character, deity);
        Assert.Contains(alignment, CharacterCreation.AlignmentsOf(character, allowed));
        return CharacterCreation.SetAge(CharacterCreation.SetAlignment(character, alignment), Low);
    }

    [Fact]
    public void ABlankCharacterHasTheSourcesStartingValues()
    {
        var blank = CharacterCreation.Blank(High);
        Assert.Equal(50, blank.Combat.BaseArmorClass);
        Assert.Equal(40, blank.Combat.BaseThac0);
        Assert.True(blank.Enabled);
        Assert.Equal(10, blank.Appearance.PartyOrder);
        Assert.Equal(255, blank.Identity.CreatureId);
        // chargen.pas:271-272: slot + (slot + 8) * 16.
        Assert.Equal([145, 162, 179, 196, 230, 247], blank.Appearance.IconColors.Select(color => (int)color));
    }

    [Theory]
    [InlineData(Race.Kender, 1, new byte[] { 92, 94 })]
    [InlineData(Race.MountainDwarf, 1, new byte[] { 94, 26, 47 })]
    [InlineData(Race.HillDwarf, 1, new byte[] { 94, 26, 47 })]
    [InlineData(Race.SilvanestiElf, 2, new byte[] { 95 })]
    [InlineData(Race.QualinestiElf, 2, new byte[] { 95 })]
    [InlineData(Race.HalfElf, 2, new byte[] { 18 })]
    [InlineData(Race.Human, 2, new byte[] { })]
    public void ARaceBringsItsIconSizeAndEffects(Race race, int size, byte[] effects)
    {
        var character = CharacterCreation.SetRace(CharacterCreation.Blank(Low), race);
        Assert.Equal(size, character.Appearance.IconSize);
        Assert.Equal(effects, character.Effects.Select(effect => effect.Id));
        Assert.All(character.Effects, effect => Assert.Equal((0, 255), (effect.Duration, effect.Strength)));
    }

    [Fact]
    public void TheClassesOfARaceAreInTheMenuOrder()
    {
        Assert.Equal<byte>([0, 2, 5, 6, 4, 7, 3], CharacterCreation.ClassesOf(Race.Human));
        Assert.Equal<byte>([0, 2, 6, 3, 8, 12, 14], CharacterCreation.ClassesOf(Race.MountainDwarf));
        Assert.Equal(14, CharacterCreation.ClassesOf(Race.HalfElf).Count);
    }

    [Fact]
    public void ARangerStartsAtLevelTwoWithItsBonus()
    {
        var ranger = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 4);
        Assert.Equal(2, ranger.Progression.ClassLevels[4]);
        Assert.Equal(210003, ranger.Progression.Experience);
        Assert.Contains(ranger.Effects, effect => effect.Id == 105);
        Assert.NotNull(ranger.Spells);
    }

    [Fact]
    public void MultiClassCharactersShareTheLowerExperience()
    {
        var triple = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.HalfElf), 9);
        Assert.Equal(70001, triple.Progression.Experience);
        Assert.Equal([1, 1, 0], [triple.Progression.ClassLevels[0], triple.Progression.ClassLevels[2], triple.Progression.ClassLevels[6]]);
        Assert.Equal(1, triple.Progression.ClassLevels[5]);
        var pair = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.HalfElf), 14);
        Assert.Equal(105002, pair.Progression.Experience);
        Assert.Null(pair.Spells);
    }

    [Fact]
    public void AKnightStartsInTheOrderOfTheCrown()
    {
        var knight = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 7);
        Assert.Equal(1, knight.Identity.KnightOrder);
    }

    [Fact]
    public void ADwarfClericHasOnlyReorxAndAPointOfThac0()
    {
        var cleric = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.HillDwarf), 0);
        Assert.Equal<byte>([6], CharacterCreation.DeitiesOf(cleric));
        var before = cleric.Combat.BaseThac0;
        var allowed = CharacterCreation.SetDeity(cleric, 3);
        var done = cleric;
        Assert.Equal(6, done.Identity.Deity);
        Assert.Equal(0x2E, allowed);
        Assert.Equal(before + 1, done.Combat.BaseThac0);
    }

    [Fact]
    public void ADeityGivesItsGiftSpells()
    {
        var cleric = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 0);
        Assert.Equal(7, CharacterCreation.DeitiesOf(cleric).Count);
        var kiri = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 0);
        var thac0 = kiri.Combat.BaseThac0;
        var allowed = CharacterCreation.SetDeity(cleric, 4);
        var mishakal = cleric;
        Assert.Equal(0x15, allowed);
        Assert.All(new[] { 104, 105, 106 }, spell => Assert.Equal(1, mishakal.Spells!.Known[spell - 1]));
        CharacterCreation.SetDeity(kiri, 3);
        Assert.Equal(1, kiri.Spells!.Known[102]);
        Assert.Equal(thac0 + 1, kiri.Combat.BaseThac0);
    }

    [Fact]
    public void ACharacterWithNoClericLevelsHasNoDeityAndAnyAlignment()
    {
        var fighter = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 2);
        Assert.False(CharacterCreation.NeedsDeity(fighter));
        var allowed = CharacterCreation.SetDeity(fighter, 5);
        var done = fighter;
        Assert.Equal(0, done.Identity.Deity);
        Assert.Equal(0xFF, allowed);
        Assert.Equal<byte>([0, 1, 3, 4, 6, 7], CharacterCreation.AlignmentsOf(done, allowed));
    }

    [Fact]
    public void AlignmentsFollowTheClassAndTheDeity()
    {
        var paladin = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 3);
        Assert.Equal<byte>([0], CharacterCreation.AlignmentsOf(paladin, 0xFF));
        var cleric = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 0);
        Assert.Equal<byte>([0, 3, 6], CharacterCreation.AlignmentsOf(cleric, 0x15));
        Assert.Equal<byte>([1, 3, 4, 7], CharacterCreation.AlignmentsOf(cleric, 0x2E));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 1)]
    [InlineData(6, 1)]
    [InlineData(1, 2)]
    [InlineData(4, 2)]
    [InlineData(7, 2)]
    public void AMagesRobeFollowsTheAlignment(byte alignment, int robe)
    {
        var mage = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 5);
        Assert.Equal(robe, CharacterCreation.SetAlignment(mage, alignment).Identity.RobeOrder);
    }

    [Fact]
    public void AgeIsRolledForOneClassAndTopOfTheRollForSeveral()
    {
        var human = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 2);
        // Fighter: 15 + 1d4, lowest 1.
        Assert.Equal(16, CharacterCreation.SetAge(human, Low).Identity.Age);
        Assert.Equal(19, CharacterCreation.SetAge(human, High).Identity.Age);
        // Cleric/Fighter takes the cleric's base plus sides * dice: 18 + 4.
        var multi = CharacterCreation.SetClass(CharacterCreation.SetRace(CharacterCreation.Blank(Low), Race.Human), 8);
        Assert.Equal(22, CharacterCreation.SetAge(multi, Low).Identity.Age);
    }

    [Fact]
    public void LowRollsAreRaisedToTheRaceAndClassMinimums()
    {
        var fighter = Made(Race.Human, 2);
        var rolled = CharacterCreation.RollAbilities(fighter, Low, null);
        // Every roll is 3 + 1 = 4; the fighter's minimums are 9 strength, 6 wisdom, 6 dexterity, 7 constitution, 6 charisma.
        Assert.Equal([9, 4, 6, 6, 7, 6], rolled.Abilities.Select(score => (int)score.Base));
        Assert.All(rolled.Abilities, score => Assert.Equal(score.Base, score.Current));
        Assert.Equal(0, rolled.ExceptionalStrength);
    }

    [Fact]
    public void HighRollsStopAtTheRaceMaximums()
    {
        var fighter = Made(Race.Human, 2);
        var rolled = CharacterCreation.RollAbilities(fighter, High, null);
        Assert.All(rolled.Abilities, score => Assert.Equal(18, score.Base));
        // An 18 strength fighter gets an exceptional strength, at most the race's 100 for a man.
        Assert.Equal(100, rolled.ExceptionalStrength);
        Assert.Equal(rolled.ExceptionalStrength, rolled.BaseExceptionalStrength);
    }

    [Fact]
    public void NoRaceAdjustsTheRolls()
    {
        // SOURCE DEFECT: the kender's +2 dexterity and -1 strength (chargen.pas:473-496) never apply.
        var kender = CharacterCreation.RollAbilities(Made(Race.Kender, 2), new Constant(3), null);
        // Every die is 3, so each roll is 9 + 1 = 10: unadjusted (the kender's +2 would make dexterity 12 and -1 strength 9).
        Assert.Equal(10, kender.Abilities[3].Base);
        Assert.Equal(10, kender.Abilities[0].Base);
    }

    [Fact]
    public void TheNewCharacterIsTrainedToTheLevelsItsExperienceBuys()
    {
        var rolled = CharacterCreation.RollAbilities(Made(Race.Human, 2), Low, null);
        Assert.Equal(500, rolled.Money.Steel);
        Assert.True(rolled.Progression.ClassLevels[2] > 1);
        Assert.Equal(0, rolled.Progression.LevelUpReady);
        Assert.False(DeathKnightsOfKrynn.Core.Characters.CharacterRules.CanLevelUp(rolled));
        Assert.True(rolled.HitPoints.Maximum > 0);
        Assert.Equal(rolled.HitPoints.Maximum, rolled.HitPoints.Current);
        Assert.Equal(12, rolled.Combat.BaseMovement);
        // Training again finds nothing more to do.
        var levels = rolled.Progression.ClassLevels.ToArray();
        CharacterCreation.AutoTrain(rolled, Low, null);
        Assert.Equal(levels, rolled.Progression.ClassLevels);
    }

    [Fact]
    public void ARerollStartsFromLevelOneAgain()
    {
        var character = CharacterCreation.RollAbilities(Made(Race.Human, 2), High, null);
        var firstLevels = character.Progression.ClassLevels.ToArray();
        CharacterCreation.RollAbilities(character, Low, null);
        Assert.Equal(firstLevels, character.Progression.ClassLevels);
    }

    [Fact]
    public void AMageLearnsItsStartingAndTrainingSpells()
    {
        var mage = Made(Race.Human, 5, alignment: 0);
        var rolled = CharacterCreation.RollAbilities(mage, Low, null);
        var known = rolled.Spells!.Known;
        // The seven first-level spells (chargen.pas:645-660) and, for a white robe, the level 3 and 5 additions (chargen.pas:1760-1790).
        Assert.All(new[] { 10, 11, 12, 15, 16, 18, 19 }, spell => Assert.Equal(1, known[spell - 1]));
        if (rolled.Progression.ClassLevels[5] >= 3)
        {
            Assert.Equal(1, known[28]);
        }
    }

    // chargen.pas:929-934.
    [Fact]
    public void OnlyAStartingExperienceCanBeModified()
    {
        var made = CharacterCreation.RollAbilities(Made(Race.Human, 2), Low, null);
        Assert.False(CharacterModification.IsModifiable(made.With(_w => { _w.Progression = made.Progression.With(_w => { _w.Experience = 5000; }); })));
        Assert.True(CharacterModification.IsModifiable(made));
        foreach (var experience in new[] { 210003, 105002, 70001 })
        {
            Assert.True(CharacterModification.IsModifiable(made.With(_w => { _w.Progression = made.Progression.With(_w => { _w.Experience = experience; }); })));
        }
    }

    private static DeathKnightsCharacter Modifiable(Race race = Race.Human, byte classId = 2)
    {
        var made = CharacterCreation.RollAbilities(Made(race, classId), Low, null);
        return made.With(_w => { _w.Progression = made.Progression.With(_w => { _w.Experience = 210003; }); });
    }

    [Fact]
    public void StrengthStopsAtTheRaceMaximumThenAddsExceptionalStrength()
    {
        var fighter = Modifiable();
        var top = fighter.With(_w => { _w.Abilities = fighter.Abilities.Select((score, i) => i == 0 ? new AbilityScore(18, 18) : score).ToArray(); });
        CharacterModification.Add(top, 0);
        Assert.Equal(18, top.Abilities[0].Current);
        Assert.Equal(1, top.ExceptionalStrength);
        CharacterModification.Subtract(top, 0);
        Assert.Equal(0, top.ExceptionalStrength);
        Assert.Equal(18, top.Abilities[0].Current);
    }

    [Fact]
    public void AbilitiesStopAtTheClassMinimum()
    {
        var fighter = Modifiable();
        var low = fighter.With(_w => { _w.Abilities = fighter.Abilities.Select((score, i) => i == 0 ? new AbilityScore(9, 9) : score).ToArray(); });
        CharacterModification.Subtract(low, 0);
        Assert.Equal(9, low.Abilities[0].Current);
    }

    [Fact]
    public void HitPointsStayBetweenTheMinimumAndTheCap()
    {
        var fighter = Modifiable();
        var floor = CharGenRules.HpMinimum(fighter);
        var down = fighter.With(_w => { _w.HitPoints = fighter.HitPoints.With(_w => { _w.Maximum = floor; _w.Current = 1; }); });
        CharacterModification.Subtract(down, CharacterModification.HitPointsField);
        Assert.Equal(floor, down.HitPoints.Maximum);
        Assert.Equal(floor, down.HitPoints.Current);
        var cap = ClassCalculator.HitPointCap(fighter);
        var up = fighter.With(_w => { _w.HitPoints = fighter.HitPoints.With(_w => { _w.Maximum = cap; }); });
        CharacterModification.Add(up, CharacterModification.HitPointsField);
        Assert.Equal(cap, up.HitPoints.Maximum);
    }

    [Fact]
    public void RestoreBringsBackTheSavedValues()
    {
        var fighter = Modifiable();
        var saved = CharacterModification.Snapshot(fighter);
        var abilities = fighter.Abilities.Select(a => a.Current).ToArray();
        var maximum = fighter.HitPoints.Maximum;
        CharacterModification.Add(fighter, 3);
        CharacterModification.Add(fighter, CharacterModification.HitPointsField);
        CharacterModification.Restore(fighter, saved);
        Assert.Equal(abilities, fighter.Abilities.Select(a => a.Current));
        Assert.Equal(maximum, fighter.HitPoints.Maximum);
    }

    [Fact]
    public void FinishMakesTheAbilitiesTheBaseOnes()
    {
        var fighter = Modifiable();
        CharacterModification.Subtract(fighter, 2);
        CharacterModification.Finish(fighter);
        var done = fighter;
        Assert.All(done.Abilities, score => Assert.Equal(score.Current, score.Base));
        Assert.Equal(done.ExceptionalStrength, done.BaseExceptionalStrength);
    }

    // chargen.pas:966-1017, 978-985.
    [Fact]
    public void TheNameFieldEditsAtTheCursor()
    {
        var edit = new NameEdit("TAS", 1).Type('B');
        Assert.Equal(("BAS", 2), (edit.Name, edit.Cursor));
        edit = new NameEdit("TAS", 3).Type('X');
        Assert.Equal(("TAX ", 4), (edit.Name, edit.Cursor));
        Assert.Equal(("TS", 2), (new NameEdit("TAS", 3).Backspace().Name, new NameEdit("TAS", 3).Backspace().Cursor));
        Assert.Equal(("TS", 2), (new NameEdit("TAS", 2).Delete().Name, 2));
        var end = new NameEdit("TAS", 3).Delete();
        Assert.Equal(("TA", 2), (end.Name, end.Cursor));
        Assert.Equal("TAS", new NameEdit("TAS", 1).Backspace().Name);
    }

    private static DeathKnightsCharacter Recruit(int experience) =>
        Made(Race.Human, 2).With(_w => { _w.Progression = Made(Race.Human, 2).Progression.With(_w => { _w.Experience = experience; }); });

    // chargen.pas:1646-1739 TrainingMenu: a level at a time, so the experience goes down to just under the level after next.
    [Fact]
    public void TrainingLowersTheExperienceSoOnlyOneLevelIsGained()
    {
        var plan = CharacterTraining.Plan(Recruit(10000), 0x08);
        Assert.Equal(TrainingOutcome.Ready, plan.Outcome);
        Assert.Equal(0x08, plan.Allowed);
        Assert.Equal(4000, plan.Character.Progression.Experience);
        Assert.Equal([(2, 2)], CharacterTraining.Becoming(plan.Character, plan.Allowed));
    }

    [Fact]
    public void TrainingNeedsTheExperienceTheTrainerAndAConsciousCharacter()
    {
        Assert.Equal(TrainingOutcome.NotEnoughExperience, CharacterTraining.Plan(Recruit(1000), 0x08).Outcome);
        Assert.Equal(1000, CharacterTraining.Plan(Recruit(1000), 0x08).Character.Progression.Experience);
        Assert.Equal(TrainingOutcome.ClassNotTrained, CharacterTraining.Plan(Recruit(10000), 0x01).Outcome);
        var down = Recruit(10000);
        Assert.Equal(TrainingOutcome.Unconscious, CharacterTraining.Plan(down.With(_w => { _w.Status = CreatureStatus.Unconscious; }), 0x08).Outcome);
        // SOURCE DEFECT: the experience is lowered before the trainer is asked, so a trainer who does not train the class still costs it.
        Assert.Equal(4000, CharacterTraining.Plan(Recruit(10000), 0x01).Character.Progression.Experience);
    }

    [Fact]
    public void ALevelGainedAddsHitPointsAndLevelsTheClass()
    {
        var plan = CharacterTraining.Plan(Recruit(10000), 0x08);
        var before = plan.Character.HitPoints.Maximum;
        var choosesASpell = CharacterTraining.LevelUp(plan.Character, plan.Allowed, new DeathKnightsOfKrynn.Core.Combat.CombatRolls(Low), null, false);
        var raised = plan.Character;
        Assert.Equal(2, raised.Progression.ClassLevels[2]);
        Assert.True(raised.HitPoints.Maximum > before);
        Assert.False(choosesASpell);
    }

    [Fact]
    public void AMagesNewLevelChoosesASpell()
    {
        var mage = Made(Race.Human, 5);
        var next = mage.With(_w => { _w.Progression = mage.Progression.With(_w => { _w.ClassLevels = [.. mage.Progression.ClassLevels.Select((l, i) => i == 5 ? (sbyte)2 : l)]; }); });
        Assert.True(CharacterTraining.ChoosesASpell(1, 0, next));
        Assert.False(CharacterTraining.ChoosesASpell(2, 0, next));
    }
}
