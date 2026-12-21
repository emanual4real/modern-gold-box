using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtacts.pas:1183-1200 SelectCombatTargets, area type 15 (Silence 25 and
/// 102, area 31). With combatAddr^.target nil after the aim, lines
/// 1189-1197 build BuildTargetList(targetX, targetY, (area and $F) shr 4,
/// 255, 1, arena) at the aimed cell and set multiTarget 1. The radius is
/// always 0 (SOURCE DEFECT), so only a creature on that cell is listed.
/// SpellSilence (magic.pas:1369-1372) then resolves the list with
/// 'is silenced'.
/// </summary>
public sealed class SilenceNoCreatureFallbackTests
{
    private const int SaveTarget = 10;

    [Theory]
    [InlineData(25)]
    [InlineData(102)]
    public void TheFallbackRadiusIsZero(byte spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == new SpellId(spell));

        Assert.Equal(31, definition.Area);
        // cbtacts.pas:1190: (31 and $F) shr 4.
        Assert.Equal(0, (definition.Area & 0x0F) >> 4);
    }

    [Fact]
    public void ACastAtACellSilencesOnlyTheCreatureOnIt()
    {
        var onCell = Enemy(2, "OnCell", new(5, 5));
        var beside = Enemy(3, "Beside", new(6, 5));
        var (session, caster) = Encounter(onCell, beside);
        // One save, for the creature on the cell: 2 fails against 10.
        var random = new SequenceRandom(2);

        var (cast, result) = CastAt(session, caster, new(5, 5), random);

        Assert.Equal([onCell.Character.Identity.Id], cast.AreaTargets);
        Assert.Equal(
            KnownEffectIds.Silence,
            Assert.Single(onCell.Character.Effects).Id);
        Assert.Empty(beside.Character.Effects);
        Assert.Equal(["OnCell is silenced"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ACastAtAnEmptyCellIsSpentOnNothing()
    {
        // ResolveSpell exits with no targets (magic.pas:850); the spell is
        // still removed (magic.pas:971).
        var beside = Enemy(3, "Beside", new(6, 5));
        var (session, caster) = Encounter(beside);
        var random = new SequenceRandom();

        var (cast, result) = CastAt(session, caster, new(5, 5), random);

        Assert.Empty(cast.AreaTargets!);
        Assert.Empty(beside.Character.Effects);
        Assert.Empty(TargetMessages(result));
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(25));
        random.AssertExhausted();
    }

    [Fact]
    public void ACellCastStillRejectsSpellsWithoutAGroundOrFallbackPath()
    {
        var (session, caster) = Encounter(Enemy(3, "Beside", new(6, 5)));
        caster.Character.Spells.SetMemorized(1, new(19));

        Assert.Throws<InvalidOperationException>(() =>
            new CombatSpellCommand(
                    SourceCombatSpellCatalog.Create(),
                    new SequenceRandom())
                .BeginAtPosition(session, caster, new(5, 5), new(19)));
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
        var cast = command.BeginAtPosition(session, caster, cell, new(25));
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
        caster.Character.Spells.SetMemorized(0, new(25));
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
