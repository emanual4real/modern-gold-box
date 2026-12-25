using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1745-1762 SpellFireball (spellDispatch 47 and 64,
/// magic.pas:2675 and 2692): range is RollDice(1, 3) * 2 + 1 for spell 64,
/// else the caster level; outside a 3D map (zone0^.view3dFlag = 0) the
/// target list becomes BuildTargetList(targetX, targetY, 2, 255, 1, arena);
/// then ResolveSpell(currentSpell, 0, False, RollDamageDice(range, 6), 9,
/// '') (magic.pas:841-874) halves the damage on a save of type 4
/// (saveEffect 2, fxengine.pas:982-986).
/// </summary>
public sealed class FireballSpellTests
{
    private static readonly SpellId Fireball = new(SpellKind.Fireball);
    private static readonly SpellId ItemFireball = new(SpellKind.Spell64);
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Fact]
    public void FireballProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Fireball);

        var profile = SourceCombatSpellCatalog.Create().Get(Fireball);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(3, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(10, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.Fireball, profile.TargetMode);
        Assert.Equal(CombatSpellDamageMode.CasterLevelDice, profile.DamageMode);
        Assert.Equal(6, profile.DiceSides);
        Assert.Equal(9, profile.ElementMask);
        Assert.Null(profile.EffectMessage);
        // gdconsts.pas:744-746: area 11, save for half (type 4), no effect.
        Assert.Equal(11, definition.Area);
        Assert.Equal(2, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.None, definition.Effect);
    }

    [Fact]
    public void ItemFireballProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == ItemFireball);

        var profile = SourceCombatSpellCatalog.Create().Get(ItemFireball);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(0, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(7, profile.Range);
        Assert.Equal(0, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.Fireball, profile.TargetMode);
        Assert.Equal(CombatSpellDamageMode.ItemFireballDice, profile.DamageMode);
        Assert.Equal(6, profile.DiceSides);
        Assert.Equal(9, profile.ElementMask);
        // gdconsts.pas:795-797.
        Assert.Equal(11, definition.Area);
        Assert.Equal(2, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.None, definition.Effect);
    }

    [Fact]
    public void OutsideA3DMapEveryCreatureWithinTwoCellsOfTheAimedCellIsHit()
    {
        // Lines 1753-1758 replace the cast-begin radius-3 list.
        var centre = Target(2, "Centre", new(8, 5));
        var edge = Target(3, "Edge", new(10, 5));
        var outside = Target(4, "Outside", new(11, 5));
        var (session, caster) = CreateEncounter(
            [centre, edge, outside],
            level: 5);
        // Caster level 5: 5d6, then one save each, nearest first.
        var random = new SequenceRandom(6, 6, 6, 6, 6, Fails, Saves);

        var result = Dispatch(
            session,
            caster,
            Fireball,
            random,
            aimed: new(8, 5),
            centre,
            edge,
            outside);

        Assert.Equal(30, result.AmountRolled);
        Assert.Equal(40 - 30, centre.Character.CurrentHitPoints);
        // fxengine.pas:984: currentDamage div 2.
        Assert.Equal(40 - 15, edge.Character.CurrentHitPoints);
        Assert.Equal(40, outside.Character.CurrentHitPoints);
        Assert.Equal(
            [centre.Character.Identity.Id, edge.Character.Identity.Id],
            result.SideApplications!.Select(
                application => application.Target.Character.Identity.Id));
        Assert.Equal(
            [false, true],
            result.SideApplications!.Select(application => application.Saved));
        Assert.Null(result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void OnA3DMapTheCastBeginListIsKept()
    {
        var centre = Target(2, "Centre", new(8, 5));
        var outside = Target(3, "Outside", new(11, 5));
        var (session, caster) = CreateEncounter(
            [centre, outside],
            level: 3,
            view3D: true);
        var random = new SequenceRandom(4, 4, 4, Fails, Fails);

        var result = Dispatch(
            session,
            caster,
            Fireball,
            random,
            aimed: new(8, 5),
            centre,
            outside);

        Assert.Equal(12, result.AmountRolled);
        Assert.Equal(40 - 12, centre.Character.CurrentHitPoints);
        Assert.Equal(40 - 12, outside.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Theory]
    // Line 1750: RollDice(1, 3) * 2 + 1 dice.
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    [InlineData(3, 7)]
    public void TheItemFireballRollsThreeFiveOrSevenDice(int d3, int dice)
    {
        var target = Target(2, "Orc", new(8, 5));
        // The caster level plays no part in spell 64's dice.
        var (session, caster) = CreateEncounter([target], level: 9);
        var random = new SequenceRandom(
            [d3, .. Enumerable.Repeat(2, dice), Fails]);

        var result = Dispatch(
            session,
            caster,
            ItemFireball,
            random,
            aimed: target.Position,
            target);

        Assert.Equal(2 * dice, result.AmountRolled);
        Assert.Equal(40 - 2 * dice, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void TheDiceAreRolledEvenWithNoTargets()
    {
        // RollDamageDice is evaluated before ResolveSpell exits on an
        // empty list (magic.pas:849).
        var (session, caster) = CreateEncounter([], level: 1);
        var random = new SequenceRandom(1, 3, 4, 5);

        var result = Dispatch(
            session,
            caster,
            ItemFireball,
            random,
            aimed: new(20, 10));

        Assert.Equal(12, result.AmountRolled);
        Assert.Equal(0, result.AmountApplied);
        Assert.Empty(result.SideApplications ?? []);
        random.AssertExhausted();
    }

    [Fact]
    public void RingOfFireResistanceUsesTheRolledDiceCount()
    {
        // RollDamageDice sets diceCount to range (fxengine.pas:633);
        // EffRingFireRes (effhndlr.pas:1383-1392) takes 2 a die, no lower
        // than diceCount, and with element bit 8 set keeps the damage.
        var target = Target(2, "Orc", new(8, 5));
        target.Character.AddEffect(new(KnownEffectIds.RingFireRes, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 1);
        // 1d3 = 1: three dice of 6 = 18; 18 - 3 * 2 = 12.
        var random = new SequenceRandom(1, 6, 6, 6, Fails);

        var result = Dispatch(
            session,
            caster,
            ItemFireball,
            random,
            aimed: target.Position,
            target);

        Assert.Equal(18, result.AmountRolled);
        Assert.Equal(40 - 12, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void ADelayedCastStrikesAroundTheAimedCreatureWhenItResolves()
    {
        var chosen = Target(2, "Chosen", new(8, 5));
        var near = Target(3, "Near", new(10, 5));
        var (session, caster) = CreateEncounter([chosen, near], level: 5);
        caster.Character.Abilities[Ability.Intelligence] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, Fireball);
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(catalog, new SequenceRandom());

        var begun = command.Begin(
            session,
            caster,
            chosen,
            Fireball,
            computerCaster: true);
        Assert.True(begun.Delayed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var outcome = command.Complete(session, caster, chosen);
        var random = new SequenceRandom(1, 1, 1, 1, 1, Fails, Fails);
        var result = new CombatSpellEffectDispatcher(catalog, random)
            .Dispatch(session, outcome);

        Assert.Equal(5, result.AmountRolled);
        Assert.Equal(40 - 5, chosen.Character.CurrentHitPoints);
        Assert.Equal(40 - 5, near.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    // Decision MG-11: DKK's burst follows the bolt, radius 3 on a 3D map and 2 outdoors (magic.pas:1050-1055, DKK).
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void TheCastBurstsWhereTheBoltLands(bool view3D, int radius)
    {
        var chosen = Target(2, "Chosen", new(8, 5));
        var (session, caster) = CreateEncounter([chosen], level: 5, view3D);
        caster.Character.Abilities[Ability.Intelligence] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, Fireball);
        var command = new CombatSpellCommand(SourceCombatSpellCatalog.Create(), new SequenceRandom());
        command.Begin(session, caster, chosen, Fireball, computerCaster: true);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var burst = command.Complete(session, caster, chosen).PresentationEvents!.Last();

        Assert.Equal(SpellPresentationEventKind.Burst, burst.Kind);
        Assert.Equal((chosen.Position, radius), (burst.Destination!.Value, burst.BurstRadius));
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        IRandom random,
        CombatPosition aimed,
        params CombatantState[] areaTargets)
    {
        var cast = new CombatSpellCastOutcome(
            spell,
            caster.Character.Identity.Id,
            areaTargets.Length == 0
                ? caster.Character.Identity.Id
                : areaTargets[0].Character.Identity.Id,
            Delayed: false,
            Completed: true,
            TargetPosition: aimed,
            AreaTargets: areaTargets
                .Select(target => target.Character.Identity.Id)
                .ToArray());
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        IReadOnlyList<CombatantState> targets,
        int level,
        bool view3D = false)
    {
        var caster = Combatant(1, "Caster", new(1, 1), CombatSide.Player);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            (sbyte)level);
        var session = new CombatSession(
            [caster, .. targets],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(26),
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
