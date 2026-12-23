using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1994-2002 SpellCauseSeriousWounds (spellDispatch 66,
/// magic.pas:2694): bonus 3 when Byte(curChar^.deity) = 4, else 1, then
/// ResolveSpell(currentSpell, 0, False, RollDamageDice(2, 8) + bonus, 8, '')
/// (magic.pas:841-874). spellTbl[66] has saveEffect 0 and effect 0, and
/// rangeBase 0, so there is no save, no effect and no attack roll.
/// </summary>
public sealed class CauseSeriousWoundsSpellTests
{
    private static readonly SpellId CauseSeriousWounds = new(SpellKind.CauseSeriousWounds);

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == CauseSeriousWounds);

        var profile = SourceCombatSpellCatalog.Create().Get(CauseSeriousWounds);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(7, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(0, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(2, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.ResolvedSingle, profile.TargetMode);
        Assert.Equal(CombatSpellDamageMode.DeityFourBonus, profile.DamageMode);
        Assert.Equal(2, profile.DiceCount);
        Assert.Equal(8, profile.DiceSides);
        Assert.Equal(8, profile.ElementMask);
        Assert.Null(profile.EffectMessage);
        // gdconsts.pas:801-803: area 4 (one pick), no save, no effect.
        Assert.Equal(4, definition.Area);
        Assert.Equal(0, definition.SaveEffect);
        Assert.Equal(EffectKind.None, definition.Effect);
    }

    [Theory]
    // Two d8 draws; bonus 1 for any deity but 4.
    [InlineData(0, 1, 1, 3)]
    [InlineData(1, 8, 8, 17)]
    [InlineData(3, 4, 5, 10)]
    [InlineData(5, 2, 6, 9)]
    // Deity 4: bonus 3.
    [InlineData(4, 1, 1, 5)]
    [InlineData(4, 8, 8, 19)]
    public void DamageIsTwoD8PlusTheDeityBonus(
        sbyte deity,
        int first,
        int second,
        int expected)
    {
        var target = Combatant(2, new(3, 5), CombatSide.Enemy);
        var (session, caster) = CreateEncounter(target, deity);
        // The deity bonus draws nothing; no save, no attack roll.
        var random = new SequenceRandom(first, second);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(expected, result.AmountApplied);
        Assert.Equal(30 - expected, target.Character.CurrentHitPoints);
        var application = Assert.Single(result.SideApplications!);
        Assert.False(application.Saved);
        Assert.Null(result.EffectApplied);
        Assert.Empty(target.Character.Effects);
        random.AssertExhausted();
    }

    [Fact]
    public void ACastThroughTheCommandDamagesTheAdjacentPick()
    {
        var target = Combatant(2, new(3, 5), CombatSide.Enemy);
        var (session, caster) = CreateEncounter(target, deity: 4);
        caster.Character.Spells.SetMemorized(0, CauseSeriousWounds);
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(catalog, new SequenceRandom());

        var begun = command.Begin(session, caster, target, CauseSeriousWounds);
        Assert.True(begun.Delayed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var outcome = command.Complete(session, caster, target);
        var random = new SequenceRandom(6, 2);
        var result = new CombatSpellEffectDispatcher(catalog, random)
            .Dispatch(session, outcome);

        // 6 + 2 + 3 (deity 4).
        Assert.Equal(11, result.AmountApplied);
        Assert.Equal(19, target.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void TheCastFacesAndFliesToTheTargetAndNamesTheDamageMagic()
    {
        var target = Combatant(2, new(3, 5), CombatSide.Enemy);
        var (session, caster) = CreateEncounter(target, deity: 0);
        caster.Character.Spells.SetMemorized(0, CauseSeriousWounds);
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(catalog, new SequenceRandom());

        command.Begin(session, caster, target, CauseSeriousWounds);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var outcome = command.Complete(session, caster, target);
        var result = new CombatSpellEffectDispatcher(
                catalog,
                new SequenceRandom(4, 5))
            .Dispatch(session, outcome);

        // magic.pas:950-964: the caster turns toward the target cell, then
        // CombatAnimateMovingIcon flies picture 18 from the caster's cell
        // to the target's. One cell east: three third-cell steps, so the
        // flight is drawn (charhlp.pas:1110-1111).
        var events = outcome.PresentationEvents!;
        var facing = Assert.Single(
            events,
            presentation => presentation.Kind ==
                SpellPresentationEventKind.CasterFacesTarget);
        Assert.Equal(
            (byte)CombatPositionGeometry.DirectionToward(
                caster.Position,
                target.Position),
            facing.IconFacing);
        var flight = Assert.Single(
            events,
            presentation => presentation.Kind ==
                SpellPresentationEventKind.ProjectileAnimation);
        Assert.Equal(caster.Position, flight.Origin);
        Assert.Equal(target.Position, flight.Destination);
        // fxengine.pas:990-1003: elementMask 8 names no element ((8 and
        // $F7) = 0) and adds "from Magic" ((8 and $08) = 8).
        Assert.Contains(
            new CombatNonWeaponDamageEvent(
                target.Character.Identity.Id,
                10,
                8),
            result.Events!);
        Assert.Equal(
            "takes 10 points of damage from Magic",
            CombatNonWeaponDamageService.DamageText(10, 8));
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            CauseSeriousWounds,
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
        CombatantState target,
        sbyte deity)
    {
        var caster = Combatant(1, new(2, 5), CombatSide.Player);
        // spellTbl[66] castClass 0 (cleric).
        caster.Character.Progression.SetClassLevel(0, 7);
        caster.Character.Identity.Deity = deity;
        caster.Character.Abilities[Ability.Wisdom] = new(18, 18);
        var session = new CombatSession(
            [caster, target],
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
        CombatPosition position,
        CombatSide side)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Combatant {id}",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 30,
            MaximumHitPoints = 30,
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
