using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatantRulesTests
{
    [Fact]
    public void InitializesCombatRuntimeFromMappedCharacterFields()
    {
        var character = CreateCombatant(1, new(1, 1)).Character;
        character.Runtime.CurrentMovement = 9;
        character.Runtime.FrontArmorClass = 15;
        character.Runtime.RearArmorClass = 13;
        character.Runtime.AdjustedThac0 = 14;
        character.Runtime.Attacks = 3;
        character.Runtime.SecondaryAttacks = 2;
        character.Runtime.AttackLevel = 4;
        character.Runtime.LevelUndead = 2;
        var combatant = new CombatantState(
            character,
            CombatSide.Enemy,
            new(1, 1),
            false);

        // combatst.pas:530-531 (CoK) zero-fill the combat record; BeginRound gives the movement.
        Assert.Equal(0, combatant.Movement);
        Assert.Equal(15, combatant.FrontArmorClass);
        Assert.Equal(13, combatant.RearArmorClass);
        Assert.Equal(14, combatant.EffectiveThac0);
        Assert.Equal(3, combatant.PrimaryHalfAttackRate);
        Assert.Equal(2, combatant.Character.Runtime.SecondaryAttacks);
        Assert.Equal(4, combatant.SweepTargets);
        Assert.Equal(2, combatant.UndeadLevel);
    }

    [Fact]
    public void PositionEnforcesArenaBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(50, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(0, 25));
    }

    [Fact]
    public void ActionPolicyBlocksHelplessActionsAndSilenceOnlyThroughItsFlags()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Movement = 10;
        combatant.CanCast = true;
        combatant.CanUseItem = true;
        combatant.Character.AddEffect(new(new(EffectKind.Helpless), 0, 1, 0));

        Assert.True(CombatActionPolicy.IsHelpless(combatant));
        Assert.False(CombatActionPolicy.CanMove(combatant));
        Assert.False(CombatActionPolicy.CanAttack(combatant));
        Assert.False(CombatActionPolicy.CanCast(combatant));
        Assert.False(CombatActionPolicy.CanUseItem(combatant));

        combatant.Character.RemoveEffect(new(EffectKind.Helpless));
        combatant.Character.AddEffect(new(new(EffectKind.Silence), 0, 1, 0));
        Assert.True(CombatActionPolicy.CanMove(combatant));
        // combat.pas:340, combatai.pas:219, 267: only castOk and
        // itemUseAllowed gate casting and item use; EffSilence
        // (effhndlr.pas:916-922) clears them when it runs.
        Assert.True(CombatActionPolicy.CanCast(combatant));
        Assert.True(CombatActionPolicy.CanUseItem(combatant));

        CombatEffectLifecycleService.ApplyAddition(combatant, new(EffectKind.Silence));
        Assert.False(CombatActionPolicy.CanCast(combatant));
        Assert.False(CombatActionPolicy.CanUseItem(combatant));
    }

    [Fact]
    public void TurnedCombatantEndsActionsWithoutGuarding()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Panicked = true;
        combatant.Initiative = 4;
        combatant.QueuedSpell = new(SpellKind.CureLightWounds);
        combatant.Movement = 6;

        Assert.True(combatant.TryGuard());
        Assert.False(combatant.Guarding);
        Assert.Equal(0, combatant.Initiative);
        Assert.Null(combatant.QueuedSpell);
        Assert.Equal(0, combatant.Movement);
    }

    [Theory]
    [InlineData(1, 0, 1, 1, GridDirection.South)]
    [InlineData(1, 1, 1, 0, GridDirection.North)]
    [InlineData(1, 1, 0, 1, GridDirection.West)]
    public void ResolvesCompassDirection(
        int fromX,
        int fromY,
        int toX,
        int toY,
        GridDirection expected)
    {
        Assert.Equal(
            expected,
            CombatPositionGeometry.DirectionToward(new(fromX, fromY), new(toX, toY)));
    }

    [Fact]
    public void RecordsFlankAngleAndTurnsAttackerTowardDefender()
    {
        var attacker = CreateCombatant(1, new(0, 0));
        var defender = CreateCombatant(2, new(1, 0), CombatSide.Enemy);
        defender.Facing = GridDirection.South;
        AttackFacing.Note(attacker, defender);
        AttackFacing.Turn(attacker, defender, fromBehind: false, defenderVisible: true);

        Assert.Equal(1, defender.AttacksTaken);
        Assert.Equal(2, defender.AttackAngles);
        Assert.Equal(GridDirection.East, attacker.Facing);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side = CombatSide.Player)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Combatant {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new() { MovementBase = 12 },
        };
        return new(character, side, position, side == CombatSide.Player);
    }
}
