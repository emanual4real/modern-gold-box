using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatScreenSessionTests
{
    [Fact]
    public void AutomaticEncounterPlaysWithoutMenuInput()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Demo Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            automatic: true);

        for (var step = 0; step < 200 && !screen.Completed; step++)
        {
            Assert.True(screen.AdvanceAutomatic());
        }

        Assert.True(screen.Completed);
        Assert.NotEmpty(screen.Actions);
        Assert.True(screen.AdvanceAutomatic());
        Assert.True(screen.ReturnRequested);
    }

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
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        var enemy = screen.Combatants.Single(
            combatant => !combatant.IsPartyMember);
        Assert.Equal(
            3,
            screen.CombatPictureId(
                enemy.Character.Identity.Id));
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
            Assert.Equal(
                screen.Result.Actions.Count,
                screen.ActionLog.Count);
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
        // cbtmap.pas:180-195 uses the current cursor cell as the focus.
        Assert.Equal(
            new CombatPosition(start.X, start.Y - 1),
            screen.FocusedMoveDestination);
        screen.MoveSelection(2);
        screen.Activate();

        Assert.Equal(
            new CombatPosition(start.X + 1, start.Y),
            screen.Current?.Position);
        Assert.Equal(
            128,
            screen.SpriteFrameOffset(
                screen.Current!.Character.Identity.Id));
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        screen.Activate();
        Assert.Equal(CombatScreenMode.Target, screen.Mode);
        // cbtacts.pas:1496-1544 centers and highlights the aimed target.
        Assert.Same(
            screen.Combatants.Single(
                combatant => !combatant.IsPartyMember),
            screen.FocusedCombatant);
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action => action.Attack is not null);
    }

    [Fact]
    public void ManualCursorRequiresAValidCreatureBeforeAttack()
    {
        // cbtacts.pas:1596-1691 moves a bounded arena cursor and validates
        // the creature/cell before accepting Enter or Target.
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
        screen.MoveSelection(1);
        screen.Activate();
        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.Target,
            screen.Mode);
        var target = screen.FocusedCombatant!;
        screen.BeginManualTarget();

        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        Assert.True(screen.ManualAimValid);
        Assert.Equal(
            target.Position,
            screen.FocusedPosition);

        screen.MoveManualTarget(10, 0);
        Assert.False(screen.ManualAimValid);
        var actionCount = screen.Actions.Count;
        screen.Activate();
        Assert.Equal(actionCount, screen.Actions.Count);
        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);

        screen.MoveManualTarget(-10, 0);
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action => action.Attack is not null);
        Assert.NotEqual(
            CombatScreenMode.ManualTarget,
            screen.Mode);
    }

    [Fact]
    public void ManualCursorBoundsToArenaEdges()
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
        screen.MoveSelection(1);
        screen.Activate();
        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();
        screen.BeginManualTarget();

        screen.MoveManualTarget(-100, -100);
        Assert.Equal(new CombatPosition(0, 0), screen.ManualAimPosition);
        screen.MoveManualTarget(100, 100);
        Assert.Equal(
            new CombatPosition(
                CombatPosition.MaximumX,
                CombatPosition.MaximumY),
            screen.ManualAimPosition);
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
    public void ManualSpellAimRejectsOutOfRangeCreature()
    {
        // magic.pas:794-805 supplies range; cbtacts.pas:1596-1684 walks
        // the line and validates the cell before target confirmation.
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
        screen.Combatants.Single(
                combatant => !combatant.IsPartyMember)
            .MoveTo(
                new CombatPosition(
                    CombatPosition.MaximumX,
                    CombatPosition.MaximumY));
        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();
        screen.MoveSelection(1);
        screen.BeginManualTarget();

        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        Assert.False(screen.ManualAimValid);
        Assert.Null(screen.ManualAimTarget);
    }

    [Fact]
    public void GroundSpellEntersPositionCursorAndQueuesCell()
    {
        // cbtacts.pas:1199-1211 selects a bare cell for area nibbles 8..14.
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(87));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();

        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        Assert.True(screen.ManualAimValid);
        Assert.Null(screen.ManualAimTarget);

        screen.MoveManualTarget(1, 0);
        screen.Activate();

        Assert.Equal(
            new CombatPosition(2, 1),
            screen.Combatants[0].QueuedSpellTargetPosition);
        Assert.Contains(
            screen.Actions,
            action =>
                action.Decision.Spell == new SpellId(87));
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

    [Fact]
    public void BaseItemsDriveEquippedWeaponAndChargedItemUse()
    {
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.AddItem(new(
            new(20),
            "Sword",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Equipped = true,
        });
        fighter.AddItem(new(
            new(21),
            "Detect Wand",
            new(2),
            new StandardItemData(1, new(11), 0))
        {
            Equipped = true,
        });
        var catalog = new BaseItemCatalog(
        [
            new(
                new(1),
                new(
                    Slot: 0,
                    Hands: 0,
                    LargeDamageRolls: 1,
                    LargeDamageDice: 8,
                    LargeDamageModifier: 0,
                    RateOfFire: 2,
                    ArmorDescription: 0,
                    DefenseFlags: 0,
                    WeaponFlag: 0,
                    SmallDamageRolls: 1,
                    SmallDamageDice: 8,
                    SmallDamageModifier: 0,
                    Range: 0,
                    ClassMask: 0,
                    Properties: 0)),
            new(
                new(2),
                new(
                    Slot: 1,
                    Hands: 0,
                    LargeDamageRolls: 0,
                    LargeDamageDice: 0,
                    LargeDamageModifier: 0,
                    RateOfFire: 0,
                    ArmorDescription: 0,
                    DefenseFlags: 0,
                    WeaponFlag: 0,
                    SmallDamageRolls: 0,
                    SmallDamageDice: 0,
                    SmallDamageModifier: 0,
                    Range: 0,
                    ClassMask: 0,
                    Properties: 0)),
        ]);
        var screen = new CombatScreenSession(
            new Party([fighter]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: catalog);

        screen.Activate();
        Assert.Equal(
            8,
            screen.Current!.PrimaryWeapon!.DamageSides);

        screen.MoveSelection(3);
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.UseItem,
            screen.Mode);
        screen.Activate();
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action => action.Decision.Intent ==
                CombatAiIntent.UseItem);
        Assert.DoesNotContain(
            fighter.Inventory,
            item => item.Type.Value == 2);
    }

    [Fact]
    public void LiveMapUsesSourceDungeonPlacement()
    {
        var barriers = new byte[256];
        Array.Fill(barriers, (byte)0x55);
        var mapState = new ExplorationMapState(
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                barriers),
            4,
            4,
            MapFacing.North);
        var encounter = CreateEncounter();
        encounter.SetupMonster(
            0,
            1,
            0,
            mapState,
            view3d: true);
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20),
            mapState);

        screen.Activate();

        Assert.NotNull(screen.Arena);
        Assert.All(
            screen.Combatants,
            combatant => Assert.InRange(
                combatant.Position.X,
                0,
                CombatPosition.MaximumX));
        Assert.DoesNotContain(
            screen.Combatants,
            combatant => combatant.Position == new CombatPosition(1, 1));
        Assert.DoesNotContain(
            screen.Combatants,
            combatant => combatant.Position == new CombatPosition(3, 1));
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
