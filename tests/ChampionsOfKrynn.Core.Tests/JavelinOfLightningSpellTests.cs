using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1964-1971 SpellJavelinOfLightning (spellDispatch 60,
/// magic.pas:2688): elementMask $04; LightningAttackAt(targetX, targetY,
/// RollDice(1, 6) + 20, 4, 0, blocked) (magic.pas:1807-1826); then
/// LightningPath(3, 20, 4, False) (magic.pas:1835-1911). Area 4 picks one
/// creature and sets targetX/targetY to its cell (cbtacts.pas:1213-1247)
/// with multiTarget left 0 (line 1128).
/// </summary>
/// <remarks>
/// Path traces use the doubled distance (2 a straight step), budget
/// 3 * 2 = 6; see <see cref="LightningBoltSpellTests"/>.
/// </remarks>
public sealed class JavelinOfLightningSpellTests
{
    private static readonly SpellId Javelin = new(SpellKind.ItemSpell60);
    private const byte Floor = 23;
    private const byte Wall = 1;
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Fact]
    public void JavelinProfileUsesTheSpellTableAndHandlerValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Javelin);

        var profile = SourceCombatSpellCatalog.Create().Get(Javelin);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(0, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(
            CombatSpellTargetMode.JavelinOfLightning,
            profile.TargetMode);
        // Line 1969: RollDice(1, 6) + 20.
        Assert.Equal(1, profile.DiceCount);
        Assert.Equal(6, profile.DiceSides);
        Assert.Equal(20, profile.Modifier);
        // Line 1968: elementMask := $04.
        Assert.Equal(0x04, profile.ElementMask);
        Assert.Equal(4, definition.Area);
        Assert.Equal(2, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.None, definition.Effect);
    }

    [Fact]
    public void TheFirstStrikeRollsAndThePathDealsAFlatTwenty()
    {
        // Caster (1,5), target A (3,5). Path: (4,5) 2, (5,5) 4 B: budget
        // 6 - 4 = 2. (6,5) 6 C: spent 2 is not below 2, so it ends; D at
        // (7,5) is out of reach.
        var aimed = Target(2, "Aimed", new(3, 5));
        var b = Target(3, "B", new(5, 5));
        var c = Target(4, "C", new(6, 5));
        var d = Target(5, "D", new(7, 5));
        var (session, caster) = CreateEncounter([aimed, b, c, d]);
        var random = new SequenceRandom(3, Fails, Saves, Fails);

        var result = Dispatch(session, caster, aimed, random);

        Assert.Equal(23, result.AmountRolled);
        Assert.Equal(40 - 23, aimed.Character.CurrentHitPoints);
        // fxengine.pas:984: 20 div 2.
        Assert.Equal(40 - 10, b.Character.CurrentHitPoints);
        Assert.Equal(40 - 20, c.Character.CurrentHitPoints);
        Assert.Equal(40, d.Character.CurrentHitPoints);
        Assert.Equal(53, result.AmountApplied);
        Assert.Equal(
            [aimed, b, c],
            result.SideApplications!.Select(application => application.Target));
        Assert.Null(result.ReflectedTarget);
        random.AssertExhausted();
    }

    [Fact]
    public void MirrorImageCanAbsorbOnlyTheFirstStrike()
    {
        // effhndlr.pas:1006-1007: the image is lost when
        // RollDice(1, strength div 16 + 1) > 1 and multiTarget = 0. The
        // first strike runs with multiTarget 0; LightningPath sets it to 1
        // (magic.pas:1863), so on the path the die is drawn but absorbs
        // nothing.
        var aimed = Target(2, "Aimed", new(3, 5));
        aimed.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 0x20, 0));
        var b = Target(3, "B", new(5, 5));
        b.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 0x20, 0));
        var (session, caster) = CreateEncounter([aimed, b]);
        // d6; A's save then image die (2 of 3); B's save then image die.
        var random = new SequenceRandom(3, Fails, 2, Fails, 2);

        var result = Dispatch(session, caster, aimed, random);

        Assert.Equal(40, aimed.Character.CurrentHitPoints);
        Assert.Equal(
            0x1F,
            aimed.Character.Effects.Single(effect =>
                effect.Id == KnownEffectIds.MirrorImage).Strength);
        Assert.Equal(40 - 20, b.Character.CurrentHitPoints);
        Assert.Equal(
            0x20,
            b.Character.Effects.Single(effect =>
                effect.Id == KnownEffectIds.MirrorImage).Strength);
        Assert.Equal(20, result.AmountApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void AReflectedFirstStrikeHitsTheCasterAndEndsTheBolt()
    {
        // Area 4 is below 8: a d10 of 1 reflects (effhndlr.pas:1582-1583).
        // The caster takes the damage (line 1595), halved by the target's
        // own save, and targetX/targetY become the caster's cell (lines
        // 1585-1586), so LightningPath exits at magic.pas:1861.
        var aimed = Target(2, "Aimed", new(3, 5));
        aimed.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 0, 0));
        var b = Target(3, "B", new(5, 5));
        var (session, caster) = CreateEncounter([aimed, b]);
        var random = new SequenceRandom(4, Fails, 1);

        var result = Dispatch(session, caster, aimed, random);

        Assert.Equal(40 - 24, caster.Character.CurrentHitPoints);
        Assert.Equal(40, aimed.Character.CurrentHitPoints);
        Assert.Equal(40, b.Character.CurrentHitPoints);
        Assert.Equal(caster.Character.Identity.Id, result.ReflectedTarget);
        Assert.Same(caster, Assert.Single(result.SideApplications!).Target);
        random.AssertExhausted();
    }

    [Fact]
    public void AnUnreflectedStrikeStillDrawsTheD10AndTheBoltGoesOn()
    {
        var aimed = Target(2, "Aimed", new(3, 5));
        aimed.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 0, 0));
        var b = Target(3, "B", new(5, 5));
        var (session, caster) = CreateEncounter([aimed, b]);
        var random = new SequenceRandom(4, Fails, 2, Fails);

        var result = Dispatch(session, caster, aimed, random);

        Assert.Equal(40 - 24, aimed.Character.CurrentHitPoints);
        Assert.Equal(40 - 20, b.Character.CurrentHitPoints);
        Assert.Null(result.ReflectedTarget);
        random.AssertExhausted();
    }

    [Fact]
    public void AWallNearTheCasterTurnsTheBoltBackWithoutTheExtraCost()
    {
        // LightningPath(3, 20, 4, False): doBounce is False, so line 1897
        // adds nothing. Caster (3,5), A (4,5), wall (5,5) on a 3D map:
        // (5,5) 2 blocks; budget 4, spent 2. Back from (5,5): (4,5) 2 A
        // (prevCr cleared), spent 0; (3,5) 4 the caster, budget 2; (2,5)
        // 6 ends it. With bounce True the cost would be 2 + 8 >= 6 and
        // nobody would be struck on the way back.
        var aimed = Target(2, "Aimed", new(4, 5));
        var (session, caster) = CreateEncounter(
            [aimed],
            view3D: true,
            walls: [new(5, 5)],
            casterPosition: new(3, 5));
        // d6; A fails then saves; the caster's natural 20 saves.
        var random = new SequenceRandom(1, Fails, Saves, Saves);

        var result = Dispatch(session, caster, aimed, random);

        Assert.Equal(40 - 21 - 10, aimed.Character.CurrentHitPoints);
        Assert.Equal(40 - 10, caster.Character.CurrentHitPoints);
        Assert.Equal(
            [aimed, aimed, caster],
            result.SideApplications!.Select(application => application.Target));
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            Javelin,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        IReadOnlyList<CombatantState> targets,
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
            5);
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
