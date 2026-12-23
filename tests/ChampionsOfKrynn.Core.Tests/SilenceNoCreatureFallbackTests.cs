using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtacts.pas:1183-1200 SelectCombatTargets, area type 15 (Silence 25 and
/// 102, area 31). With combatAddr^.target nil after the aim, lines
/// 1189-1197 build BuildTargetList(targetX, targetY, (area and $F) shr 4,
/// 255, 1, arena) at the aimed cell and set multiTarget 1. CoK's radius is
/// always 0 (SOURCE DEFECT); by user override (2026-12-21) the port uses
/// DKK's radius of 1 (cbtacts.pas:1137).
/// SpellSilence (magic.pas:1369-1372) then resolves the list with
/// 'is silenced'.
/// </summary>
public sealed class SilenceNoCreatureFallbackTests
{
    private const int SaveTarget = 10;

    [Fact]
    public void ACastAtAnEmptyCellSilencesCreaturesWithinOneCell()
    {
        // User override (2026-12-21), DKK cbtacts.pas:1137: radius 31 shr 4.
        var beside = Enemy(2, "Beside", new(6, 5));
        var away = Enemy(3, "Away", new(7, 5));
        var (session, caster) = Encounter(beside, away);
        var random = new SequenceRandom(2);

        var (cast, result) = CastAt(session, caster, new(5, 5), random);

        Assert.Equal([beside.Character.Identity.Id], cast.AreaTargets);
        Assert.Empty(away.Character.Effects);
        Assert.Equal(["Beside is silenced"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void SilenceAtTurnStartLosesAPendingSpell()
    {
        // User override (2026-12-21), DKK effhndlr.pas:846-863.
        var (session, caster) = Encounter(Enemy(3, "Away", new(9, 5)));
        caster.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 0));
        caster.QueuedSpell = new(SpellKind.Silence15Radius);

        var preparation = session.PrepareTurn(caster);

        Assert.False(preparation.CanAct);
        Assert.Null(caster.QueuedSpell);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.Silence15Radius));
        Assert.Contains(
            session.TakeEvents(),
            combatEvent => combatEvent is CombatSpellLostEvent);
    }

    // User override (2026-12-21): "(Silenced)" only while blocked.
    [Fact]
    public void TheSilencedLabelFollowsTheBlockNotThePosition()
    {
        var beside = Enemy(3, "Beside", new(3, 5));
        var (session, caster) = Encounter(beside);
        beside.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 0));
        Assert.False(CombatCreatureInfoSnapshot.Capture(caster).Silenced);

        session.PrepareTurn(caster);

        Assert.False(caster.CanCast);
        Assert.Contains(
            session.TakeEvents().OfType<CombatCreatureInfoEvent>(),
            print => print.Info.Silenced);
    }

    [Fact]
    public void ACellCastStillRejectsSpellsWithoutAGroundOrFallbackPath()
    {
        var (session, caster) = Encounter(Enemy(3, "Beside", new(6, 5)));
        caster.Character.Spells.SetMemorized(1, new(SpellKind.Shield));

        Assert.Throws<InvalidOperationException>(() =>
            new CombatSpellCommand(
                    SourceCombatSpellCatalog.Create(),
                    new SequenceRandom())
                .BeginAtPosition(session, caster, new(5, 5), new(SpellKind.Shield)));
    }

    private static (CombatSpellCastOutcome Cast, CombatSpellEffectResult Result)
        CastAt(
            CombatSession session,
            CombatantState caster,
            CombatPosition cell,
            IRandom random)
    {
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(catalog, random);
        var cast = command.BeginAtPosition(session, caster, cell, new(SpellKind.Silence15Radius));
        // spellTbl[25] cast time 5: one initiative step of delay.
        Assert.True(cast.Delayed);
        AdvanceTo(session, caster);
        cast = command.CompleteAtPosition(session, caster, cell);
        Assert.Equal(cell, cast.TargetPosition);
        return (
            cast,
            new CombatSpellEffectDispatcher(catalog, random)
                .Dispatch(session, cast));
    }

    private static string[] TargetMessages(CombatSpellEffectResult result) =>
        (result.SideApplications ?? [])
            .SelectMany(application => application.PresentationEvents)
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text ?? string.Empty)
            .ToArray();

    private static void AdvanceTo(
        CombatSession session,
        CombatantState combatant)
    {
        while (!ReferenceEquals(session.Current, combatant))
        {
            Assert.True(session.AdvanceTurn());
        }
    }

    private static (CombatSession Session, CombatantState Caster) Encounter(
        params CombatantState[] enemies)
    {
        var caster = Combatant(1, "Caster", new(2, 5), CombatSide.Player);
        caster.Character.Abilities[Ability.Wisdom] = new(18, 18);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            3);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Silence15Radius));
        var session = new CombatSession(
            [caster, .. enemies],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        AdvanceTo(session, caster);
        return (session, caster);
    }

    private static CombatantState Enemy(
        int id,
        string name,
        CombatPosition position)
    {
        var enemy = Combatant(id, name, position, CombatSide.Enemy);
        enemy.Character.SavingThrows.Set(4, SaveTarget);
        return enemy;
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
                side == CombatSide.Player
                    ? CharacterClass.Cleric
                    : CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Appearance = new() { IconDimensions = 1 },
        };
        return new(character, side, position, side == CombatSide.Player);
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
