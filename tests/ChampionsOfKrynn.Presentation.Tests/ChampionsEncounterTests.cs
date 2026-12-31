using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ChampionsEncounterTests
{
    // combatst.pas:721-813 PlaceAllCreatures: everyone in play gets a square and an icon; a fallen member's body lies on the arena.
    [Fact]
    public void TheCreaturesAreMadeAndPlaced()
    {
        var fallen = Member(2, "Fallen");
        fallen.InPlay = false;
        fallen.Status = CreatureStatus.Dead;

        var encounter = Encounter(Member(1, "Hero"), fallen);

        var fight = encounter.Session.Fight;
        Assert.Equal(5, fight.Creatures.Count);
        Assert.All(fight.Creatures.Where(c => c.IsInPlay), c => Assert.Equal(1, c.IconSize));
        var body = Assert.Single(fight.Bodies);
        Assert.Equal(31, fight.State.Arena.TerrainId(body.X, body.Y));
        Assert.Equal(15, fight.State.RoundLimit);
        Assert.Equal(3, encounter.MonsterPictures.Count);
        Assert.All(encounter.MonsterPictures.Values, picture => Assert.Equal(9, picture));
    }

    // combat.pas:CombatMain to postcbt.pas: a fight played out is read by the screens after it.
    [Fact]
    public void TheFinishedFightGivesItsResult()
    {
        var hero = Member(1, "Hero");
        using var session = Encounter(hero).Session;
        Assert.Throws<InvalidOperationException>(() => session.Result);
        session.Fight.Cues.ClearWindow();

        // Every party member is left to the computer, as no player's hook is set.
        while (session.Step())
        {
        }

        var result = session.Result;
        Assert.Equal(CombatOutcome.PlayerVictory, result.Outcome.Outcome);
        Assert.Equal(1, result.Outcome.PlayerSurvivors);
        Assert.Equal(0, result.Outcome.EnemySurvivors);
        Assert.True(result.Outcome.EffectsRemoved.ContainsKey(hero.Identity.Id));
        Assert.Empty(result.Outcome.BankReturns);
        Assert.Same(result, session.Result);
    }

    // postcbt.pas:617-638 BankPoolClone: a weapon left in stone goes back to its owner.
    [Fact]
    public void ADisarmedWeaponIsGivenBack()
    {
        var hero = Member(1, "Hero");
        using var session = Encounter(hero).Session;
        var weapon = new Item(new(1), "Sword", new(1), new StandardItemData(0, 0, 0));
        session.Fight.DisarmedWeapons.Add((hero.Identity.Id, weapon));
        while (session.Step())
        {
        }

        var returned = Assert.Single(session.Result.Outcome.BankReturns);

        Assert.False(returned.Failed);
        Assert.Single(hero.Inventory);
        Assert.Equal(hero.Identity.Id, session.Result.Outcome.LastBankOwner);
    }

    // eclvm.pas:266: undeadCount goes up once for each LOAD MONSTER of an undead creature, not once for each copy.
    [Fact]
    public void TurnAttemptsAreLimitedByTheUndeadLoadsNotTheCreatures()
    {
        var loads = new EclEncounterState();
        loads.LoadMonster(Skeleton, 3, 9);
        loads.LoadMonster(7, 2, 9);
        loads.LoadMonster(Skeleton, 4, 9);

        using var session = Encounter(loads, Member(1, "Hero")).Session;

        Assert.Equal(2, session.Ai.UndeadCount);
    }

    private static ChampionsEncounterFight Encounter(params Character[] members)
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 3, 9);
        return Encounter(encounter, members);
    }

    private static ChampionsEncounterFight Encounter(EclEncounterState encounter, params Character[] members)
    {
        return ChampionsEncounter.Create(new ChampionsEncounterSetup(
            new Party(members), encounter, new Catalog(), new BaseItemCatalog([new(new(1), new(0, 1, 1, 8, 0, 2, 0, 0, 0, 1, 8, 0, 0, 0, 0))]), new Highest())
        {
            Overland = true,
        });
    }

    private static Character Member(int id, string name) => Character(id, name, Race.Human, 100);

    private static Character Character(int id, string name, Race race, int hitPoints)
    {
        var character = new Character(new CharacterIdentity(new(id), name, race, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = (byte)hitPoints,
            MaximumHitPoints = (byte)hitPoints,
            Progression = new() { BaseThac0 = 60, BaseArmorClass = 10, MovementBase = 12 },
        };
        character.Runtime.Attacks = 2;
        character.Runtime.SetUnarmedProfile(0, (byte)(race == Race.Monster ? 1 : 10), 8, 0);
        return character;
    }

    private const byte Skeleton = 8;

    private sealed class Catalog : IEclCreatureCatalog
    {
        public Character Create(byte creatureId, int encounterIndex)
        {
            var monster = Character(1_000 + encounterIndex, "Goblin", Race.Monster, 1);
            monster.Runtime.Hostile = 1;
            monster.Runtime.LevelUndead = (sbyte)(creatureId == Skeleton ? 1 : 0);
            return monster;
        }
    }

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }
}
