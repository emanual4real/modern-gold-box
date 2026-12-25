using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1913-1922 SpellLightningBolt (spellDispatch 51): dmg :=
/// RollDice(caster level, 6); elementMask $0C; LightningAttackAt on the
/// aimed cell (magic.pas:1807-1826), then LightningPath(7, dmg, 4, True)
/// (magic.pas:1835-1911). Each creature struck saves (type 4) for half
/// (InflictNonWeaponDamage saveReduction 2, fxengine.pas:982-986).
/// </summary>
/// <remarks>
/// Path traces use the source's doubled distance: 2 a straight step, 3 a
/// diagonal (pathing.pas:118-166). The pass stops at a new creature, at
/// terrain costing more than 1, off the arena, or once req.distance
/// reaches the remaining budget; each stop is attacked; then
/// budget -= req.distance - spent (magic.pas:1902-1907).
/// </remarks>
public sealed class LightningBoltSpellTests
{
    private static readonly SpellId LightningBolt = new(SpellKind.LightningBolt);
    private const byte Floor = 23;
    private const byte Wall = 1;
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Fact]
    public void LightningBoltProfileUsesTheSpellTableAndHandlerValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == LightningBolt);

        var profile = SourceCombatSpellCatalog.Create().Get(LightningBolt);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(3, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(CombatSpellTargetMode.LightningBolt, profile.TargetMode);
        Assert.Equal(6, profile.DiceSides);
        // magic.pas:1919: elementMask := $0C.
        Assert.Equal(0x0C, profile.ElementMask);
        Assert.Equal(8, definition.Area);
        Assert.Equal(2, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.None, definition.Effect);
    }

    [Fact]
    public void TheBoltRunsSevenCellsBeyondTheAimedCell()
    {
        // Caster (1,5), aimed (3,5). Pass from (3,5): (4,5) 2, (5,5) 4,
        // (6,5) 6 B: stop, budget 14 - 6 = 8. (7,5) 8 >= 8: stop, budget 6.
        // (8,5) 10, (9,5) 12, (10,5) 14 C: each stop costs 2; at (10,5)
        // spent 2 is not below budget 2, so the bolt ends there.
        var aimed = Target(2, "Aimed", new(3, 5));
        var beyond = Target(3, "Beyond", new(6, 5));
        var last = Target(4, "Last", new(10, 5));
        var outside = Target(5, "Outside", new(11, 5));
        var (session, caster) = CreateEncounter(
            [aimed, beyond, last, outside],
            level: 3);
        // 3d6, then the saves in the order struck.
        var random = new SequenceRandom(4, 4, 4, Fails, Saves, Fails);

        var result = Dispatch(session, caster, random, aimed: new(3, 5));

        Assert.Equal(12, result.AmountRolled);
        Assert.Equal(40 - 12, aimed.Character.CurrentHitPoints);
        Assert.Equal(40 - 6, beyond.Character.CurrentHitPoints);
        Assert.Equal(40 - 12, last.Character.CurrentHitPoints);
        Assert.Equal(40, outside.Character.CurrentHitPoints);
        Assert.Equal(30, result.AmountApplied);
        Assert.Equal(
            [aimed, beyond, last],
            result.SideApplications!.Select(application => application.Target));
        Assert.Equal(
            [false, true, false],
            result.SideApplications!.Select(application => application.Saved));
        random.AssertExhausted();
    }

    [Fact]
    public void EachStrikeRecordsElectricalDamage()
    {
        var aimed = Target(2, "Aimed", new(3, 5));
        var (session, caster) = CreateEncounter([aimed], level: 2);
        session.TakeEvents();
        var random = new SequenceRandom(3, 4, Fails);

        var result = Dispatch(session, caster, random, aimed: new(3, 5));

        // fxengine.pas:991-1003: mask $0C and $F7 = 4 "from Electricity";
        // ($0C and $08) <> $0C, so no "from Magic".
        Assert.Contains(
            new CombatNonWeaponDamageEvent(
                aimed.Character.Identity.Id,
                7,
                0x0C),
            result.Events!);
        Assert.Equal(
            "takes 7 points of damage from Electricity",
            CombatNonWeaponDamageService.DamageText(7, 0x0C));
        random.AssertExhausted();
    }

    [Fact]
    public void TheDiceAreDrawnWhenNothingIsStruck()
    {
        var (session, caster) = CreateEncounter([], level: 2);
        var random = new SequenceRandom(6, 6);

        var result = Dispatch(session, caster, random, aimed: new(20, 10));

        Assert.Equal(12, result.AmountRolled);
        Assert.Equal(0, result.AmountApplied);
        Assert.Empty(result.SideApplications!);
        random.AssertExhausted();
    }

    [Fact]
    public void OnA3DMapAWallTurnsTheBoltBackThroughTheAimedCreature()
    {
        // Caster (1,5), aimed A (7,5), wall (9,5). (8,5) 2, (9,5) 4: the
        // wall blocks. Back to the caster is 16 > 8: no extra cost. Budget
        // 14 - 4 = 10, spent 4. Reversed pass from (9,5): (8,5) 2, (7,5) 4
        // A (prevCr was cleared): struck again; spent 4 - 4 = 0. Then
        // (6,5) 6 .. (4,5) 10 B: stop, budget 4. (3,5) 12, (2,5) 14: end.
        var aimed = Target(2, "Aimed", new(7, 5));
        var between = Target(3, "Between", new(4, 5));
        var (session, caster) = CreateEncounter(
            [aimed, between],
            level: 3,
            view3D: true,
            walls: [new(9, 5)]);
        var random = new SequenceRandom(2, 2, 2, Fails, Fails, Fails);

        var result = Dispatch(session, caster, random, aimed: new(7, 5));

        Assert.Equal(40 - 12, aimed.Character.CurrentHitPoints);
        Assert.Equal(40 - 6, between.Character.CurrentHitPoints);
        Assert.Equal(
            [aimed, aimed, between],
            result.SideApplications!.Select(application => application.Target));
        Assert.Equal(40, caster.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void AFirstBounceNearTheCasterDoublesTheDistance()
    {
        // DKK magic.pas:2003-2015 (MG-12). Caster (5,5), aimed A (7,5), wall
        // (9,5). The aimed cell is struck first. Wall stop at 4, back to the
        // caster 8, so the pass counts 8 and the budget is 14 - 8 = 6. Back:
        // (7,5) 4 A again; the cost is at least 2, budget 4. (6,5) 6, budget
        // 2; (5,5) 8 is the caster: struck, budget 0.
        var aimed = Target(2, "Aimed", new(7, 5));
        var (session, caster) = CreateEncounter(
            [aimed],
            level: 3,
            view3D: true,
            walls: [new(9, 5)],
            casterPosition: new(5, 5));
        var random = new SequenceRandom(2, 2, 2, Fails, Fails, Fails);

        var result = Dispatch(session, caster, random, aimed: new(7, 5));

        Assert.Equal(40 - 12, aimed.Character.CurrentHitPoints);
        Assert.Equal(
            [aimed, aimed, caster],
            result.SideApplications!.Select(application => application.Target));
        random.AssertExhausted();
    }

    [Fact]
    public void AfterABounceTheBoltKeepsGoingWhileItHasBudget()
    {
        // DKK magic.pas:2009-2015 (MG-12). Caster (1,5), aimed A (3,5), D
        // (6,5), C (7,5), wall (8,5). Out: D at 6 (budget 8), C at 8 (budget
        // 6), wall at 10 (budget 4). Back: (7,5) 2 C, cost at least 2, budget
        // 2; (6,5) 4 D, budget 0.
        var aimed = Target(2, "Aimed", new(3, 5));
        var d = Target(3, "D", new(6, 5));
        var c = Target(4, "C", new(7, 5));
        var (session, caster) = CreateEncounter(
            [aimed, d, c],
            level: 1,
            view3D: true,
            walls: [new(8, 5)]);
        var random = new SequenceRandom(5, Fails, Fails, Fails, Fails, Fails);

        var result = Dispatch(session, caster, random, aimed: new(3, 5));

        Assert.Equal(
            [aimed, d, c, c, d],
            result.SideApplications!.Select(application => application.Target));
        Assert.Equal(40 - 10, d.Character.CurrentHitPoints);
        Assert.Equal(40 - 10, c.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void OutsideA3DMapAWallStopsTheBoltButDoesNotTurnIt()
    {
        // LightningAttackAt blocks only when zone0^.view3dFlag = 1
        // (magic.pas:1816-1817). (9,5) costs 255 > 1, so the pass stops
        // there (4, budget 10) and carries on: (11,5) 8 B.
        var aimed = Target(2, "Aimed", new(7, 5));
        var past = Target(3, "Past", new(11, 5));
        var (session, caster) = CreateEncounter(
            [aimed, past],
            level: 3,
            walls: [new(9, 5)]);
        var random = new SequenceRandom(1, 1, 1, Fails, Fails);

        var result = Dispatch(session, caster, random, aimed: new(7, 5));

        Assert.Equal(
            [aimed, past],
            result.SideApplications!.Select(application => application.Target));
        random.AssertExhausted();
    }

    [Fact]
    public void AReflectingTargetStillDrawsItsD10()
    {
        // effhndlr.pas:1582-1583: RollDice(1, 10) is evaluated before the
        // area test, so it is drawn though area 8 can never reflect.
        var aimed = Target(2, "Aimed", new(3, 5));
        aimed.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 0, 0));
        var (session, caster) = CreateEncounter([aimed], level: 1);
        // 1d6, the save, then condition 6's d10.
        var random = new SequenceRandom(4, Fails, 1);

        Dispatch(session, caster, random, aimed: new(3, 5));

        Assert.Equal(40 - 4, aimed.Character.CurrentHitPoints);
        Assert.Equal(40, caster.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        IRandom random,
        CombatPosition aimed)
    {
        var cast = new CombatSpellCastOutcome(
            LightningBolt,
            caster.Character.Identity.Id,
            session.GetArenaOccupant(aimed)?.Character.Identity.Id ??
                caster.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            TargetPosition: aimed,
            AreaTargets: []);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        IReadOnlyList<CombatantState> targets,
        int level,
        bool view3D = false,
        IReadOnlyList<CombatPosition>? walls = null,
        CombatPosition? casterPosition = null)
    {
        var caster = Combatant(
            1,
            "Caster",
            casterPosition ?? new(1, 5),
            CombatSide.Player);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            (sbyte)level);
        var arena = new CombatArenaState(Floor);
        foreach (var wall in walls ?? [])
        {
            arena.SetTerrainId(wall, Wall);
        }
        var session = new CombatSession(
            [caster, .. targets],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: arena,
            view3D: view3D);
        session.Start();
        session.BeginRound();
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return (session, caster);
    }

    private static CombatantState Target(
        int id,
        string name,
        CombatPosition position)
    {
        var target = Combatant(id, name, position, CombatSide.Enemy);
        target.Character.SavingThrows.Set(4, SaveTarget);
        return target;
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
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 40,
            MaximumHitPoints = 40,
            Appearance = new() { IconDimensions = 1 },
        };
        character.Runtime.Hostile = side == CombatSide.Player ? (sbyte)0 : (sbyte)1;
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                throw new InvalidOperationException(
                    $"Unexpected draw {index + 1} ({minimumInclusive}-{maximumInclusive}).");
            }
            var value = values[index++];
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }

        public void AssertExhausted() =>
            Assert.Equal(values.Length, index);
    }
}
