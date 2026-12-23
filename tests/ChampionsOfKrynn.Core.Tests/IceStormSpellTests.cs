using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2223-2226 SpellIceStorm (spellDispatch 87, magic.pas:2715):
/// ResolveSpell(currentSpell, 0, False, RollDamageDice(3, 10), 10, '').
/// spellTbl[87] (gdconsts.pas:864-866): level 4, range base 0 plus 1 a
/// level, area 10, saveEffect 0, no effect, cast time 4. Area 10 takes
/// cbtacts.pas:1201-1210: a ground pick, then BuildTargetList(targetX,
/// targetY, 10 and 7 = 2, 255, 1, arena) with multiTarget 1. The handler
/// keeps that list. ResolveSpell (magic.pas:841-874) rolls no save, then
/// InflictNonWeaponDamage (fxengine.pas:974-1033) runs condition 6 with
/// elementMask $0A (cold and magical).
/// </summary>
public sealed class IceStormSpellTests
{
    private static readonly SpellId IceStorm = new(SpellKind.IceStorm);

    [Fact]
    public void IceStormProfileUsesTheSpellTableAndHandlerValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == IceStorm);

        var profile = SourceCombatSpellCatalog.Create().Get(IceStorm);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(4, profile.CastTime);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(CombatSpellTargetMode.ResolvedSingle, profile.TargetMode);
        Assert.Equal(CombatSpellDamageMode.Fixed, profile.DamageMode);
        Assert.Equal(3, profile.DiceCount);
        Assert.Equal(10, profile.DiceSides);
        Assert.Equal(0, profile.Modifier);
        // magic.pas:2225: element 10.
        Assert.Equal(0x0A, profile.ElementMask);
        Assert.Null(profile.EffectMessage);
        // gdconsts.pas:864-866.
        Assert.Equal(4, definition.Level);
        Assert.Equal(0, definition.RangeBase);
        Assert.Equal(1, definition.RangePerLevel);
        Assert.Equal(10, definition.Area);
        Assert.Equal(0, definition.SaveEffect);
        Assert.Equal(EffectKind.None, definition.Effect);
        Assert.Equal(1, definition.CombatOk);
    }

    [Fact]
    public void AGroundCastStrikesEveryCreatureWithinTwoCellsWithNoSave()
    {
        // cbtacts.pas:1201-1210: the radius-2 list from the aimed cell
        // takes every side (filter 255), the caster's allies too, nearest
        // first (pathing.pas:300 SortTargets).
        var centre = Combatant(2, "Centre", new(6, 5), CombatSide.Enemy);
        var ally = Combatant(3, "Ally", new(7, 5), CombatSide.Player);
        var edge = Combatant(4, "Edge", new(8, 5), CombatSide.Enemy);
        var outside = Combatant(5, "Outside", new(9, 5), CombatSide.Enemy);
        var (session, caster) = CreateEncounter(
            [centre, ally, edge, outside],
            level: 7);
        caster.Character.Abilities[Ability.Intelligence] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, IceStorm);
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(catalog, new SequenceRandom());

        var begun = command.BeginAtPosition(
            session,
            caster,
            new(6, 5),
            IceStorm);
        Assert.True(begun.Delayed);
        // cbtacts.pas:1288-1300: no aim and no list when the cast begins.
        Assert.Null(begun.AreaTargets);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var outcome = command.CompleteAtPosition(session, caster, new(6, 5));
        Assert.Equal(
            [
                centre.Character.Identity.Id,
                ally.Character.Identity.Id,
                edge.Character.Identity.Id,
            ],
            outcome.AreaTargets);
        // Only the three d10: saveEffect 0 skips RollSavingThrow
        // (magic.pas:855-856), and range base 0 is no attack roll.
        var random = new SequenceRandom(7, 8, 9);
        var result = new CombatSpellEffectDispatcher(catalog, random)
            .Dispatch(session, outcome);

        Assert.Equal(24, result.AmountRolled);
        Assert.Equal(72, result.AmountApplied);
        Assert.Equal(40 - 24, centre.Character.CurrentHitPoints);
        Assert.Equal(40 - 24, ally.Character.CurrentHitPoints);
        Assert.Equal(40 - 24, edge.Character.CurrentHitPoints);
        Assert.Equal(40, outside.Character.CurrentHitPoints);
        Assert.Equal(
            [false, false, false],
            result.SideApplications!.Select(application => application.Saved));
        Assert.Null(result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void TheDamageReadsFromCold()
    {
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(1, 2, 3);

        var result = Dispatch(session, caster, random, target);

        // fxengine.pas:995-1002: $0A and $F7 = 2 is "from Cold", and
        // ($0A and $08) <> $0A, so "from Magic" is not added.
        Assert.Contains(
            new CombatNonWeaponDamageEvent(target.Character.Identity.Id, 6, 0x0A),
            result.Events!);
        Assert.Equal(
            "takes 6 points of damage from Cold",
            CombatNonWeaponDamageService.DamageText(6, 0x0A));
        random.AssertExhausted();
    }

    [Theory]
    // fxengine.pas:356-359: bit $08 lets resistance cancel the damage;
    // chance := resist + (11 - 7) * 5 = 30.
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void MagicResistanceCanCancelTheDamage(int d100, bool resisted)
    {
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        target.Character.Runtime.MagicResistance = 10;
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(5, 5, 5, d100);

        var result = Dispatch(session, caster, random, target);

        Assert.Equal(resisted ? 0 : 15, result.AmountApplied);
        Assert.Equal(
            resisted ? 40 : 40 - 15,
            target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void ResistColdHalvesTheDamage()
    {
        // effhndlr.pas:827-833 EffResistCold: element bit $02.
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        target.Character.AddEffect(new(KnownEffectIds.ResistCold, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(10, 10, 1);

        var result = Dispatch(session, caster, random, target);

        Assert.Equal(21, result.AmountRolled);
        Assert.Equal(40 - 10, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void ImmunityToColdCancelsTheDamage()
    {
        // effhndlr.pas:1941-1944 EffImmuneCold: element bit $02.
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        target.Character.AddEffect(new(KnownEffectIds.ImmuneCold, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(10, 10, 10);

        var result = Dispatch(session, caster, random, target);

        Assert.Equal(0, result.AmountApplied);
        Assert.Equal(40, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void ColdVulnerabilityDoublesTheDamage()
    {
        // effhndlr.pas:1316-1321 EffColdVulnerable: element bit $02 with no
        // save made doubles the damage.
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        target.Character.AddEffect(new(KnownEffectIds.ColdVulnerable, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(2, 3, 4);

        Dispatch(session, caster, random, target);

        Assert.Equal(40 - 18, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void MirrorImageDrawsItsDieButCannotAbsorbTheStorm()
    {
        // cbtacts.pas:1209 sets multiTarget; EffMirrorImage
        // (effhndlr.pas:1004-1013) rolls its die first and then lets a
        // multi-target spell through.
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        target.Character.AddEffect(new(KnownEffectIds.MirrorImage, 0, 0x20, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(1, 1, 1, 2);

        Dispatch(session, caster, random, target);

        Assert.Equal(40 - 3, target.Character.CurrentHitPoints);
        Assert.Equal(
            0x20,
            target.Character.Effects.Single(effect =>
                effect.Id == KnownEffectIds.MirrorImage).Strength);
        random.AssertExhausted();
    }

    [Fact]
    public void AReflectionDieOfOneDoesNotTurnTheStorm()
    {
        // effhndlr.pas:1582-1583: the d10 is drawn, but area 10 is neither
        // below 8 nor above 14.
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        target.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(4, 4, 4, 1);

        Dispatch(session, caster, random, target);

        Assert.Equal(40 - 12, target.Character.CurrentHitPoints);
        Assert.Equal(40, caster.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void TheMinorGlobeDoesNotStopALevelFourSpell()
    {
        // effhndlr.pas:1402-1406: the globe stops spells below level 4.
        var target = Combatant(2, "Orc", new(6, 5), CombatSide.Enemy);
        target.Character.AddEffect(new(KnownEffectIds.MinorGlobe, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(3, 3, 3);

        Dispatch(session, caster, random, target);

        Assert.Equal(40 - 9, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void TheDiceAreRolledEvenWithNoTargets()
    {
        // RollDamageDice is evaluated before ResolveSpell exits on an
        // empty list (magic.pas:849-850).
        var (session, caster) = CreateEncounter([], level: 7);
        var random = new SequenceRandom(1, 2, 3);

        var result = Dispatch(session, caster, random);

        Assert.Equal(6, result.AmountRolled);
        Assert.Equal(0, result.AmountApplied);
        Assert.Empty(result.SideApplications ?? []);
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        IRandom random,
        params CombatantState[] areaTargets)
    {
        var aimed = areaTargets.Length == 0
            ? new CombatPosition(6, 5)
            : areaTargets[0].Position;
        var cast = new CombatSpellCastOutcome(
            IceStorm,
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
        IReadOnlyList<CombatantState> others,
        int level)
    {
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            (sbyte)level);
        var session = new CombatSession(
            [caster, .. others],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return (session, caster);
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
