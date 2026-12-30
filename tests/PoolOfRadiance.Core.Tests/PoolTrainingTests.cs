using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Tests;

/// <summary>OVL16.PAS:1198-1400 and 2130-2162, and RES12.PAS:1823-1878.</summary>
public sealed class PoolTrainingTests
{
    private sealed class HighDice : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    private static PoolCharacter Member(CharacterClass which, byte level, int experience, ushort gold = 1000)
    {
        var character = new PoolCharacter { Race = Race.Human, Experience = experience };
        character.Abilities[(int)Ability.Strength] = 10;
        character.Abilities[(int)Ability.Constitution] = 10;
        character.Abilities[(int)Ability.Wisdom] = 10;
        character.Abilities[(int)Ability.Dexterity] = 10;
        character.ClassLevels[(int)which] = level;
        character.Coins[(int)CoinKind.Gold] = gold;
        return character;
    }

    [Theory]
    [InlineData(Race.Dwarf, 7, 16, true)]
    [InlineData(Race.Dwarf, 7, 17, false)]
    [InlineData(Race.Dwarf, 8, 17, true)]
    [InlineData(Race.Elf, 5, 16, true)]
    [InlineData(Race.Elf, 6, 17, true)]
    [InlineData(Race.Elf, 7, 18, true)]
    [InlineData(Race.Gnome, 5, 17, true)]
    [InlineData(Race.Gnome, 5, 18, false)]
    [InlineData(Race.Halfling, 4, 16, true)]
    [InlineData(Race.HalfElf, 6, 17, false)]
    [InlineData(Race.Human, 8, 10, false)]
    public void RaceAndStrengthLimitTheFighter(Race race, byte level, byte strength, bool capped)
    {
        var character = Member(CharacterClass.Fighter, level, 0);
        character.Race = race;
        character.Abilities[(int)Ability.Strength] = strength;

        Assert.Equal(capped, PoolTraining.Capped(character, CharacterClass.Fighter));
    }

    // DECIDED (user, 2026-12-30): the Krynn games' magenta name, on PoR's experience (level 2 fighter: 2001) and limits.
    [Theory]
    [InlineData(1, 2000, false)]
    [InlineData(1, 2001, true)]
    [InlineData(8, 999999, false)]
    public void ANameIsReadyOnTheExperienceForTheNextLevel(byte level, int experience, bool ready)
    {
        IPartyMember member = Member(CharacterClass.Fighter, level, experience, gold: 0);

        Assert.Equal(ready, member.ReadyToTrain);
    }

    // RES12.PAS:1062-1076: the monsters' side is yellow, which the shared panel puts ahead of a level to gain.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void AMonsterSideIsAnOpponent(byte side, bool opponent)
    {
        var character = Member(CharacterClass.Fighter, 1, 0);
        character.Side = side;

        Assert.Equal(opponent, ((IPartyMember)character).IsOpponent);
    }

    [Fact]
    public void PaladinsAndRangersTrainToLevelEightOnDeathKnightsExperience()
    {
        Assert.Equal((2751, 175001, 0), (PoolTraining.NextLevel(CharacterClass.Paladin, 1),
            PoolTraining.NextLevel(CharacterClass.Paladin, 7), PoolTraining.NextLevel(CharacterClass.Paladin, 8)));
        Assert.Equal((2251, 150001), (PoolTraining.NextLevel(CharacterClass.Ranger, 1),
            PoolTraining.NextLevel(CharacterClass.Ranger, 7)));
    }

    [Fact]
    public void AHallRefusesInOrderAndCutsExperienceEvenSo()
    {
        Assert.Equal(PoolTrainingOutcome.CannotPay,
            PoolTraining.Plan(Member(CharacterClass.Fighter, 1, 5000, gold: 999), 8).Outcome);
        var fighter = Member(CharacterClass.Fighter, 1, 100000);
        Assert.Equal(PoolTrainingOutcome.ClassNotTrained, PoolTraining.Plan(fighter, 1).Outcome);
        Assert.Equal(4000, fighter.Experience);
        Assert.Equal(PoolTrainingOutcome.NotEnoughExperience,
            PoolTraining.Plan(Member(CharacterClass.Fighter, 1, 2000), 8).Outcome);
        Assert.Equal((PoolTrainingOutcome.Ready, (byte)8),
            PoolTraining.Plan(Member(CharacterClass.Fighter, 1, 2001), 0xFF));
    }

    // OVL16.PAS:1235-1239: asked before the fee.
    [Fact]
    public void OnlyTheConsciousTrain()
    {
        var fighter = Member(CharacterClass.Fighter, 1, 2001, gold: 0);
        fighter.Status = CreatureStatus.Unconscious;

        Assert.Equal(PoolTrainingOutcome.NotConscious, PoolTraining.Plan(fighter, 8).Outcome);
    }

    // OVL16.PAS:1235-1335 with StingCheat: no state, money, experience or hall check, and no fee.
    [Fact]
    public void TheCheatTrainsAnyoneForNothing()
    {
        var fighter = Member(CharacterClass.Fighter, 1, 0, gold: 10);
        fighter.Status = CreatureStatus.Unconscious;

        var plan = PoolTraining.Plan(fighter, 0, cheat: true);
        PoolTraining.LevelUp(fighter, plan.Allowed, new DiceRoller(new HighDice()), free: true);

        Assert.Equal((PoolTrainingOutcome.Ready, (byte)8), plan);
        Assert.Equal((2, 0, 10), (fighter.Level(CharacterClass.Fighter), fighter.Experience, PoolCoins.GoldValue(fighter)));
    }

    // OVL16.PAS:1283-1295: a class at its race's limit stays, and the experience is still cut.
    [Fact]
    public void TheCheatKeepsTheLimitsAndCutsTheExperience()
    {
        var fighter = Member(CharacterClass.Fighter, 1, 100000);
        PoolTraining.Plan(fighter, 0, cheat: true);
        Assert.Equal(4000, fighter.Experience);

        var dwarf = Member(CharacterClass.Fighter, 8, 0);
        dwarf.Race = Race.Dwarf;
        Assert.Equal(PoolTrainingOutcome.NotEnoughExperience, PoolTraining.Plan(dwarf, 0, cheat: true).Outcome);
    }

    // OVL16.PAS:1343-1349.
    [Fact]
    public void ALevelGivesBackADrainedLevelsShareOfTheLostHitPoints()
    {
        var fighter = Member(CharacterClass.Fighter, 1, 2001, gold: 1200);
        (fighter.DrainedLevels, fighter.LostHitPoints) = (2, 11);

        PoolTraining.LevelUp(fighter, 8, new DiceRoller(new HighDice()));

        Assert.Equal((1, 6), (fighter.DrainedLevels, fighter.LostHitPoints));
    }

    [Fact]
    public void ALevelCostsAThousandGoldAndAddsHitPoints()
    {
        var fighter = Member(CharacterClass.Fighter, 1, 2001, gold: 1200);
        fighter.MaximumHitPoints = 10;
        fighter.CurrentHitPoints = 7;
        fighter.RolledHitPoints = 10;

        var chooses = PoolTraining.LevelUp(fighter, 8, new DiceRoller(new HighDice()));

        Assert.False(chooses);
        Assert.Equal(2, fighter.Level(CharacterClass.Fighter));
        Assert.Equal((20, 17, 20), (fighter.MaximumHitPoints, fighter.CurrentHitPoints, fighter.RolledHitPoints));
        Assert.Equal(200, PoolCoins.GoldValue(fighter));
    }

    [Fact]
    public void AMagicUsersNewLevelOffersTheUnknownSpellsOfItsSlots()
    {
        var mage = Member(CharacterClass.MagicUser, 2, 5001);
        mage.KnownSpells[15] = true;

        Assert.True(PoolTraining.LevelUp(mage, 1, new DiceRoller(new HighDice())));

        var spells = PoolTraining.LearnableSpells(mage);
        Assert.Contains(21, spells);
        Assert.DoesNotContain(15, spells);
        Assert.All(spells, spell => Assert.Equal(1, ClassTables.Spells[spell].Class));
        Assert.Equal("Magic Missile", SpellNames.All[15]);
    }

    // Level 9 lies past the declared thief and saving throw tables.
    [Fact]
    public void AThiefReachesLevelNine()
    {
        var thief = Member(CharacterClass.Thief, 8, 110001);
        thief.Race = Race.Human;

        PoolTraining.LevelUp(thief, 4, new DiceRoller(new HighDice()));

        Assert.Equal(9, thief.Level(CharacterClass.Thief));
        Assert.Equal([11, 10, 10, 14, 11], thief.SavingThrows.Select(value => (int)value));
        Assert.Equal(98, thief.ThiefSkills[6]);
    }

    [Theory]
    [InlineData(1000, 995, 0)]
    [InlineData(0, 1000, 0)]
    [InlineData(0, 50, 300)]
    public void PayingAThousandGoldLeavesTheDifference(int copper, int gold, int platinum)
    {
        var character = new PoolCharacter();
        character.Coins[(int)CoinKind.Copper] = (ushort)copper;
        character.Coins[(int)CoinKind.Gold] = (ushort)gold;
        character.Coins[(int)CoinKind.Platinum] = (ushort)platinum;
        var before = PoolCoins.GoldValue(character);

        PoolCoins.Pay(character, 1000);

        Assert.Equal(before - 1000, PoolCoins.GoldValue(character));
    }

    [Fact]
    public void ChangeComesBackInTheLargestCoins()
    {
        var character = new PoolCharacter();
        character.Coins[(int)CoinKind.Platinum] = 1;

        PoolCoins.Pay(character, 2);

        Assert.Equal([0, 0, 0, 3, 0, 0, 0], character.Coins.Select(count => (int)count));
    }

    [Fact]
    public void AValueThatOnlyRoundsUpPaysWhatThereIs()
    {
        var character = new PoolCharacter();
        character.Coins[(int)CoinKind.Gold] = 999;
        character.Coins[(int)CoinKind.Electrum] = 1;
        Assert.Equal(1000, PoolCoins.GoldValue(character));

        PoolCoins.Pay(character, 1000);

        Assert.All(character.Coins, count => Assert.Equal(0, count));
    }
}
