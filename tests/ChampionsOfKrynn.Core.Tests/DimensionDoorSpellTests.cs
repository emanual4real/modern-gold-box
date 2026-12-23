using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2128-2145 SpellDimensionDoor (spellDispatch 83,
/// magic.pas:2711): IsValidCreatureLoc(caster, targetX, targetY, False)
/// at line 2142, then 'teleports' at line 2144 whatever the result.
/// </summary>
public sealed class DimensionDoorSpellTests
{
    private static readonly SpellId DimensionDoor = new(SpellKind.DimensionDoor);

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        // gdconsts.pas spellTbl[83]: castTime 1, rangeBase 0, combatOk 1,
        // area 8 (KnownSpellDefinitions).
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == DimensionDoor);

        var profile = SourceCombatSpellCatalog.Create().Get(DimensionDoor);

        Assert.True(profile.TeleportsCaster);
        Assert.False(profile.EmptySourceHandler);
        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        // cbtacts.pas:1284: castTime div 3 = 0, so the cast is immediate.
        Assert.Equal(0, profile.InitiativeDelay);
        Assert.Equal(8, definition.Area);
    }

    [Fact]
    public void AnOpenCellMovesTheCasterAndPrintsTeleports()
    {
        // cbtmap.pas:590-592 and 596-613: the probe at the new cell passes
        // and the grid is rebuilt with the caster there.
        var (session, caster, enemy) = CreateEncounter();
        var destination = new CombatPosition(6, 4);

        var result = Dispatch(session, caster, enemy, destination);

        Assert.Equal(destination, caster.Position);
        Assert.Same(caster, session.GetArenaOccupant(destination));
        Assert.Null(session.GetArenaOccupant(new(1, 1)));
        Assert.Null(result.SavingThrow);
        Assert.Equal(0, result.AmountRolled);
        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        Assert.Equal(new CombatPosition(2, 1), enemy.Position);
        AssertTeleportsMessage(result, caster);
    }

    [Fact]
    public void AnOccupiedCellStillPrintsTeleportsAndKeepsTheRejectedCell()
    {
        // cbtmap.pas:593-594: another creature under the footprint fails
        // the probe after lines 590-591 moved the position.
        // SOURCE DEFECT: magic.pas:2142 ignores locOk, and line 2144 prints
        // 'teleports' anyway.
        var (session, caster, enemy) = CreateEncounter();

        var result = Dispatch(session, caster, enemy, enemy.Position);

        Assert.Equal(enemy.Position, caster.Position);
        Assert.True(caster.IsInPlay);
        AssertTeleportsMessage(result, caster);
        // PORT DEFECT: line 594 takes the caster off the grid at the next
        // BuildArenaArrays; the port keeps it on the grid (see
        // CombatSpellEffectDispatcher.DispatchDimensionDoor).
    }

    [Fact]
    public void AnImpassableCellStillPrintsTeleports()
    {
        // cbtmap.pas:593: impassable terrain under the footprint fails.
        var arena = new CombatArenaState(26);
        var destination = new CombatPosition(6, 4);
        arena.SetTerrainId(destination, 1);
        var (session, caster, enemy) = CreateEncounter(arena);

        var result = Dispatch(session, caster, enemy, destination);

        Assert.Equal(destination, caster.Position);
        AssertTeleportsMessage(result, caster);
    }

    [Fact]
    public void WithoutAGroundCellTheChosenCreaturesCellIsUsed()
    {
        // cbtacts.pas:1094-1107: a computer caster's SelectSpellTarget
        // sets targetX/targetY to its target's cell, which the probe then
        // finds occupied.
        var (session, caster, enemy) = CreateEncounter();

        var result = Dispatch(session, caster, enemy, destination: null);

        Assert.Equal(enemy.Position, caster.Position);
        AssertTeleportsMessage(result, caster);
    }

    [Fact]
    public void AGroundCastIsSpentImmediatelyAndMovesTheCaster()
    {
        // magic.pas:946-972 CastSpell: targeting, 'casts', RemoveSpell,
        // then the handler. Range is 3 per level (spellTbl[83]); a
        // level-7 mage reaches 21.
        var (session, caster, _) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            7);
        caster.Character.Abilities[Ability.Intelligence] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, DimensionDoor);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var destination = new CombatPosition(8, 1);
        var catalog = SourceCombatSpellCatalog.Create();

        var cast = new CombatSpellCommand(catalog, new ThrowingRandom())
            .BeginAtPosition(session, caster, destination, DimensionDoor);
        var result = new CombatSpellEffectDispatcher(
                catalog,
                new ThrowingRandom())
            .Dispatch(session, cast);

        Assert.True(cast.Completed);
        Assert.False(cast.Delayed);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == DimensionDoor);
        Assert.Equal(destination, caster.Position);
        Assert.Equal(
            SpellPresentationEventKind.CastMessage,
            result.PresentationEvents![0].Kind);
        Assert.Equal(
            "Caster teleports",
            result.PresentationEvents[^1].Text);
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        CombatPosition? destination)
    {
        var cast = new CombatSpellCastOutcome(
            DimensionDoor,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            TargetPosition: destination,
            AreaTargets: destination is null ? null : []);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new ThrowingRandom())
            .Dispatch(session, cast);
    }

    private static void AssertTeleportsMessage(
        CombatSpellEffectResult result,
        CombatantState caster)
    {
        var message = Assert.Single(result.PresentationEvents!);
        Assert.Equal(SpellPresentationEventKind.TargetMessage, message.Kind);
        Assert.Equal(caster.Character.Identity.Id, message.Target);
        Assert.Equal("Caster teleports", message.Text);
        Assert.False(message.EffectAnimation);
    }

    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Enemy) CreateEncounter(
        CombatArenaState? arena = null)
    {
        var caster = Combatant(1, "Caster", new(1, 1), CombatSide.Player);
        var enemy = Combatant(2, "Enemy", new(2, 1), CombatSide.Enemy);
        var session = new CombatSession(
            [caster, enemy],
            new FixedRandom(1),
            arenaMap: arena ?? new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        return (session, caster, enemy);
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Mage,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Appearance = new() { IconDimensions = 1 },
        };
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class ThrowingRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            throw new InvalidOperationException(
                "Dimension Door draws no random number.");
    }
}
