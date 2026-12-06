using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatScreenSessionTests
{
    [Fact]
    public void RunsEncounterAndRequiresExplicitReturn()
    {
        var player = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var screen = new CombatScreenSession(
            new Party([player]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        while (!screen.Completed)
        {
            Assert.Equal(CombatScreenMode.Commands, screen.Mode);
            screen.MoveSelection(5 - screen.Selection);
            screen.Activate();
        }

        var result = Assert.IsType<CombatEncounterResult>(
            screen.Result);
        Assert.NotEqual(
            CombatOutcome.Continuing,
            result.Outcome.Outcome);
        Assert.False(screen.ReturnRequested);
        Assert.NotNull(screen.Outcome);
        Assert.NotEmpty(screen.Combatants);
        if (screen.Result!.Actions.Count > 1)
        {
            screen.MoveAction(-1);
            Assert.InRange(
                screen.ActionSelection,
                0,
                screen.Result.Actions.Count - 1);
            Assert.NotEqual(
                "No combat actions were recorded.",
                screen.ActionSummary);
        }

        screen.Activate();

        Assert.True(screen.ReturnRequested);
    }

    [Fact]
    public void PlayerCanMoveWithDirectionMenu()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var start = screen.Current!.Position;
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CombatScreenMode.Move, screen.Mode);
        screen.MoveSelection(2);
        screen.Activate();

        Assert.Equal(
            new CombatPosition(start.X + 1, start.Y),
            screen.Current?.Position);
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        screen.Activate();
        Assert.Equal(CombatScreenMode.Target, screen.Mode);
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action => action.Attack is not null);
    }

    [Fact]
    public void PlayerCanSelectAndCastMemorizedSpell()
    {
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(11));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        screen.MoveSelection(2);
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.CastSpell,
            screen.Mode);
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.CastTarget,
            screen.Mode);
        screen.Activate();

        Assert.True(
            screen.Actions.Any(
                action => action.Spell is not null),
            screen.Status);
        Assert.DoesNotContain(
            mage.Spells.Memorized,
            slot => slot?.Spell == new SpellId(11));
    }

    [Fact]
    public void PlayerCanUseScrollSpellAsItemSource()
    {
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.AddItem(new(
            new(10),
            "Detect Scroll",
            new(40),
            new ScrollData(
                new(new(11), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        });
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        screen.MoveSelection(3);
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.UseItem,
            screen.Mode);
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.UseTarget,
            screen.Mode);
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action => action.Decision.Intent ==
                CombatAiIntent.UseItem);
        Assert.Empty(mage.Inventory);
    }

    private static EclEncounterState CreateEncounter()
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        return encounter;
    }

    private static Character CreateCharacter(
        int id,
        string name,
        Race race,
        byte hitPoints,
        CharacterClass characterClass =
            CharacterClass.Fighter) =>
        new(
            new(
                new(id),
                name,
                race,
                characterClass,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = hitPoints,
            Progression = new()
            {
                BaseThac0 = 10,
                BaseArmorClass = 5,
                MovementBase = 12,
                RolledHitPoints = hitPoints,
            },
        };

    private sealed class CreatureCatalog : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) =>
            CreateCharacter(
                1_000 + encounterIndex,
                "Goblin",
                Race.Monster,
                1);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
