using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1440-1513 SpellStinkingCloud (spellDispatch 34,
/// magic.pas:2662): a cloud node on the four cloudDirs cells from the aimed
/// cell (center, east, southeast, south; gdconsts.pas:578) on the live
/// cells (on the arena, movement cost below 255), effect 40 on the caster
/// (AddEffect(curChar, 40, lvl, lvl + ownCnt * 16, True)), 'Creates a
/// noxious cloud', then ConsiderTerrainEffects(creature, 1)
/// (fxengine.pas:506-544) once for each creature on the cells.
/// </summary>
public sealed class StinkingCloudSpellTests
{
    private static readonly SpellId StinkingCloud = new(SpellKind.StinkingCloud);
    private const byte SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 15;

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == StinkingCloud);

        var profile = SourceCombatSpellCatalog.Create().Get(StinkingCloud);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(2, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(3, profile.Range);
        Assert.Equal(0, profile.InitiativeDelay);
        Assert.Equal(
            CombatSpellTargetMode.StinkingCloud,
            profile.TargetMode);
        // gdconsts.pas:705-707: mage (castClass 3) level 2, area 9 (ground
        // pick), duration 1 a level, effect 30.
        Assert.Equal(3, definition.CastClass);
        Assert.Equal(2, definition.Level);
        Assert.Equal(9, definition.Area);
        Assert.Equal(EffectKind.StinkingCough, definition.Effect);
    }

    [Fact]
    public void TheCloudCoversTheFourCellsAndTheCasterGetsEffect40()
    {
        var (session, caster) = CreateEncounter([], level: 5);
        var aimed = new CombatPosition(10, 10);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, aimed, random);

        var node = Assert.Single(session.Terrain.Clouds);
        Assert.Same(node, result.StinkingCloud);
        Assert.Equal(caster.Character.Identity.Id, node.Owner);
        Assert.Equal(0, node.InstanceId);
        Assert.Equal(aimed, node.Origin);
        CombatPosition[] cells =
        [
            new(10, 10), new(11, 10), new(11, 11), new(10, 11),
        ];
        Assert.Equal(
            cells.OrderBy(cell => (cell.X, cell.Y)),
            node.UnderlyingTerrain.Keys.OrderBy(cell => (cell.X, cell.Y)));
        foreach (var cell in cells)
        {
            Assert.True(session.Terrain.IsStinkingCloud(cell));
            Assert.Equal((byte)30, session.GetArenaTerrainId(cell.X, cell.Y));
        }
        Assert.False(session.Terrain.IsStinkingCloud(new(9, 10)));
        Assert.False(session.Terrain.IsStinkingCloud(new(12, 12)));
        // magic.pas:1468: AddEffect(curChar, 40, lvl, lvl + 0 * 16, True).
        var effect = Assert.Single(
            caster.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.ClearStinkingCloud);
        Assert.Equal(5, effect.Duration);
        Assert.Equal(5, effect.Strength);
        Assert.Equal(1, effect.OnRemove);
        Assert.Empty(result.TerrainEffects!);
        random.AssertExhausted();
    }

    [Fact]
    public void TheCasterMessageIsFollowedByAPauseAndAClear()
    {
        var (session, caster) = CreateEncounter([], level: 5);

        var result = Dispatch(
            session,
            caster,
            new(10, 10),
            new SequenceRandom());

        // magic.pas:1504-1507.
        var index = IndexOf(result, caster, "Creates a noxious cloud");
        var message = (CombatCreatureMessageEvent)result.Events[index];
        Assert.False(message.Pause);
        Assert.IsType<CombatPauseEvent>(result.Events[index + 1]);
        Assert.IsType<CombatMessageWindowClearedEvent>(
            result.Events[index + 2]);
    }

    [Fact]
    public void ImpassableAndOffArenaCellsAreNotCovered()
    {
        // magic.pas:1477-1480: activeCells[i] is 1 only for a terrain index
        // above 0 whose movement cost is below 255. Terrain 1 costs 255;
        // GetArenaContents gives 0 off the arena (cbtmap.pas:251-257).
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(CombatPosition.MaximumX, 11), 1);
        var (session, caster) = CreateEncounter([], level: 5, arena);
        var aimed = new CombatPosition(CombatPosition.MaximumX, 10);

        var result = Dispatch(session, caster, aimed, new SequenceRandom());

        var node = Assert.Single(session.Terrain.Clouds);
        Assert.Equal([aimed], node.UnderlyingTerrain.Keys);
        Assert.True(session.Terrain.IsStinkingCloud(aimed));
        Assert.False(session.Terrain.IsStinkingCloud(
            new(CombatPosition.MaximumX, 11)));
        Assert.Equal(
            (byte)1,
            session.GetArenaTerrainId(CombatPosition.MaximumX, 11));
        Assert.Same(node, result.StinkingCloud);
    }

    [Fact]
    public void ASavedCreatureStartsToCough()
    {
        var target = Target(2, "Orc", new(11, 10));
        var (session, caster) = CreateEncounter([target], level: 5);
        target.ItemUseAllowed = true;
        // fxengine.pas:520-526: the type-0 save, then RollDice(1, 4) + 1.
        var random = new SequenceRandom(Saves, 2);

        var result = Dispatch(session, caster, new(10, 10), random);

        var coughing = Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Coughing);
        Assert.Equal(3, coughing.Duration);
        Assert.Equal(255, coughing.Strength);
        Assert.Equal(0, coughing.OnRemove);
        Assert.False(target.Character.HasEffect(KnownEffectIds.Helpless));
        // effhndlr.pas:1021-1026 EffCoughing.
        Assert.False(target.ItemUseAllowed);
        Assert.False(target.CanCast);
        var terrain = Assert.Single(result.TerrainEffects!);
        Assert.Equal(target.Character.Identity.Id, terrain.Character);
        Assert.True(terrain.EncounteredCloud);
        Assert.True(terrain.SavingThrow!.Saved);
        Assert.Equal(KnownEffectIds.Coughing, terrain.EffectApplied);
        Assert.Equal(caster.Character.Identity.Id, terrain.CloudOwner);
        // AddEffectWithMessage's text, then EffCoughing's paused line.
        var start = Array.FindIndex(
            result.Events.ToArray(),
            step => step is CombatEffectMessageEvent
            {
                Text: "starts to cough",
            });
        Assert.True(start >= 0);
        var cough = Assert.IsType<CombatCreatureMessageEvent>(
            result.Events[start + 1]);
        Assert.Equal("is coughing", cough.Text);
        Assert.True(cough.Pause);
        random.AssertExhausted();
    }

    [Fact]
    public void ACreatureThatCannotUseItemsCoughsWithoutTheLine()
    {
        var target = Target(2, "Orc", new(11, 10));
        var (session, caster) = CreateEncounter([target], level: 5);
        // BeginRound resets the flag, so it is cleared after the setup.
        target.ItemUseAllowed = false;
        var random = new SequenceRandom(Saves, 1);

        var result = Dispatch(session, caster, new(10, 10), random);

        Assert.True(target.Character.HasEffect(KnownEffectIds.Coughing));
        Assert.DoesNotContain(
            result.Events,
            step => step is CombatCreatureMessageEvent
            {
                Text: "is coughing",
            });
        random.AssertExhausted();
    }

    [Fact]
    public void AFailedSaveLeavesTheCreatureHelplessFromNausea()
    {
        var target = Target(2, "Orc", new(10, 11));
        var (session, caster) = CreateEncounter([target], level: 5);
        var random = new SequenceRandom(Fails, 4);

        var result = Dispatch(session, caster, new(10, 10), random);

        var helpless = Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Helpless);
        Assert.Equal(5, helpless.Duration);
        Assert.False(target.Character.HasEffect(KnownEffectIds.Coughing));
        Assert.Contains(
            result.Events,
            step => step is CombatEffectMessageEvent
            {
                Text: "chokes and gags from nausea",
            });
        Assert.False(Assert.Single(result.TerrainEffects!).SavingThrow!.Saved);
        random.AssertExhausted();
    }

    [Fact]
    public void ACreatureOnSeveralCloudCellsTakesTheCloudOnce()
    {
        // Icon size 2 covers its cell and the one south: cloud cells 1 and
        // 4. magic.pas:1508-1510 clears entry 4.
        var target = Target(2, "Ogre", new(10, 10));
        target.Character.Appearance = new() { IconDimensions = 2 };
        var (session, caster) = CreateEncounter([target], level: 5);
        var random = new SequenceRandom(Saves, 1);

        var result = Dispatch(session, caster, new(10, 10), random);

        Assert.Single(result.TerrainEffects!);
        random.AssertExhausted();
    }

    [Fact]
    public void CreaturesTakeTheCloudInCellOrder()
    {
        // magic.pas:1511-1512: cells 1-4 are center, east, southeast,
        // south.
        var south = Target(2, "South", new(10, 11));
        var southeast = Target(3, "Southeast", new(11, 11));
        var east = Target(4, "East", new(11, 10));
        var (session, caster) = CreateEncounter(
            [south, southeast, east],
            level: 5);
        var random = new SequenceRandom(Saves, 1, Fails, 1, Saves, 1);

        var result = Dispatch(session, caster, new(10, 10), random);

        Assert.Equal(
            [
                east.Character.Identity.Id,
                southeast.Character.Identity.Id,
                south.Character.Identity.Id,
            ],
            result.TerrainEffects!.Select(effect => effect.Character));
        Assert.True(east.Character.HasEffect(KnownEffectIds.Coughing));
        Assert.True(southeast.Character.HasEffect(KnownEffectIds.Helpless));
        Assert.True(south.Character.HasEffect(KnownEffectIds.Coughing));
        random.AssertExhausted();
    }

    [Fact]
    public void UndeadAndHelplessCreaturesRollNoSave()
    {
        // fxengine.pas:519-520: levelUndead 0 and no effect 31 or 99.
        var undead = Target(2, "Skeleton", new(11, 10));
        undead.UndeadLevel = 1;
        var helpless = Target(3, "Sleeper", new(10, 11));
        helpless.Character.AddEffect(new(KnownEffectIds.Helpless, 0, 0, 0));
        var (session, caster) = CreateEncounter([undead, helpless], level: 5);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, new(10, 10), random);

        Assert.All(
            result.TerrainEffects!,
            effect =>
            {
                Assert.True(effect.EncounteredCloud);
                Assert.Null(effect.SavingThrow);
            });
        Assert.False(undead.Character.HasEffect(KnownEffectIds.Coughing));
        random.AssertExhausted();
    }

    [Fact]
    public void TheLastNodeIsNotCountedAmongTheCastersClouds()
    {
        // SOURCE DEFECT (magic.pas:1460-1463): the list's last node is
        // never counted, so the second cloud is numbered 0 again and the
        // third 1 (lvl + 1 * 16).
        var (session, caster) = CreateEncounter([], level: 5);

        Dispatch(session, caster, new(2, 2), new SequenceRandom());
        Dispatch(session, caster, new(6, 2), new SequenceRandom());
        Dispatch(session, caster, new(10, 2), new SequenceRandom());

        Assert.Equal(
            [0, 0, 1],
            session.Terrain.Clouds.Select(node => (int)node.InstanceId));
        Assert.Equal(
            [5, 5, 21],
            caster.Character.Effects
                .Where(effect => effect.Id == KnownEffectIds.ClearStinkingCloud)
                .Select(effect => (int)effect.Strength));
    }

    [Fact]
    public void Effect40ClearsTheNodeItNumbers()
    {
        // effhndlr.pas:1150-1157: the first node owned by the creature
        // with instanceId = strength div 16.
        var (session, caster) = CreateEncounter([], level: 5);
        Dispatch(session, caster, new(2, 2), new SequenceRandom());
        Dispatch(session, caster, new(6, 2), new SequenceRandom());
        Dispatch(session, caster, new(10, 2), new SequenceRandom());

        Assert.True(session.ClearStinkingCloud(
            caster.Character.Identity.Id,
            21));

        Assert.Equal(
            [new CombatPosition(2, 2), new CombatPosition(6, 2)],
            session.Terrain.Clouds.Select(node => node.Origin));
        Assert.False(session.Terrain.IsStinkingCloud(new(10, 2)));
        Assert.True(session.Terrain.IsStinkingCloud(new(6, 2)));
    }

    [Fact]
    public void AnOverlappingCloudKeepsTheCellsCoveredWhenTheFirstClears()
    {
        // effhndlr.pas:1185-1194 redraws every remaining cloud's live
        // cells after one clears.
        var (session, caster) = CreateEncounter([], level: 5);
        Dispatch(session, caster, new(10, 10), new SequenceRandom());
        Dispatch(session, caster, new(11, 10), new SequenceRandom());

        // Both clouds are numbered 0; the first node in the list clears.
        Assert.True(session.ClearStinkingCloud(
            caster.Character.Identity.Id,
            5));

        Assert.False(session.Terrain.IsStinkingCloud(new(10, 10)));
        Assert.True(session.Terrain.IsStinkingCloud(new(11, 10)));
        Assert.True(session.Terrain.IsStinkingCloud(new(11, 11)));
    }

    [Fact]
    public void WithoutAGroundPickTheCloudIsOnTheTargetsCell()
    {
        // cbtacts.pas:1094-1107: a creature pick sets targetX/targetY to
        // its cell.
        var target = Target(2, "Orc", new(20, 12));
        var (session, caster) = CreateEncounter([target], level: 5);
        var cast = new CombatSpellCastOutcome(
            StinkingCloud,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true);

        new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new SequenceRandom(Saves, 1))
            .Dispatch(session, cast);

        Assert.Equal(
            new CombatPosition(20, 12),
            Assert.Single(session.Terrain.Clouds).Origin);
        Assert.True(target.Character.HasEffect(KnownEffectIds.Coughing));
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatPosition aimed,
        IRandom random)
    {
        // cbtacts.pas:1201-1210: area 9 allows a ground pick.
        var cast = new CombatSpellCastOutcome(
            StinkingCloud,
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            TargetPosition: aimed);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static int IndexOf(
        CombatSpellEffectResult result,
        CombatantState creature,
        string text)
    {
        for (var index = 0; index < result.Events.Count; index++)
        {
            if (result.Events[index] is CombatCreatureMessageEvent message &&
                message.Creature == creature.Character.Identity.Id &&
                message.Text == text)
            {
                return index;
            }
        }
        throw new InvalidOperationException($"No '{text}' message.");
    }

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        IReadOnlyList<CombatantState> targets,
        int level,
        CombatArenaState? arena = null)
    {
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
        // spellTbl[34] castClass 3 (mage).
        caster.Character.Progression.SetClassLevel(5, (sbyte)level);
        var session = new CombatSession(
            [caster, .. targets],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: arena ?? new CombatArenaState(23));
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
        target.Character.SavingThrows.Set(0, SaveTarget);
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
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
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
