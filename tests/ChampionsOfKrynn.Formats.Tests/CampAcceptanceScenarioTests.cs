using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.Camp;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CampAcceptanceScenarioTests
{
    [Fact]
    public void RestCastMessagesAndMultipleSaveSlotsRoundTrip()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"cok-acceptance-{Guid.NewGuid():N}");
        try
        {
            var caster = CreateCharacter(1, "Healer", CharacterClass.Cleric);
            var target = CreateCharacter(2, "Patient", CharacterClass.Fighter);
            caster.Progression.SetClassLevel(
                (int)CharacterClass.Cleric,
                1);
            caster.Abilities[Ability.Wisdom] = new(10, 10);
            // gametime.pas:123-150,507,535: a sole renewed effect may lose its rest flag.
            caster.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, 7, 1));
            target.MaximumHitPoints = 20;
            target.CurrentHitPoints = 5;
            caster.Spells.SetMemorized(0, new(3), pending: true);
            var session = new CampSession(new Party([caster, target]));
            var rest = new CampRestCommand(
                new CampSpellPreparation(KnownSpellDefinitions.All),
                new CompleteRestService());
            var output = new StringWriter();
            var presentation = new ConsoleCampPresentation(TextReader.Null, output);

            var restResult = rest.Execute(session.Party);
            var timeAdvance = session.AdvanceRestTime(restResult.ElapsedMinutes);
            presentation.WriteRestResult(restResult);
            presentation.WriteSpellCompletions(restResult.Completions, session.Party);
            presentation.WriteExpiredEffects(timeAdvance.ExpiredEffects);

            var castResult = new CampCastCommand(new FixedRandom(4))
                .Execute(caster, target, new(3));
            Assert.True(
                castResult.Succeeded,
                castResult.FailureReason);
            presentation.WriteCastResult(castResult);
            new PartySaveWriter().Write(session, directory, 'A');
            target.CurrentHitPoints = 6;
            new PartySaveWriter().Write(session, directory, 'B');

            var reader = new PartySaveReader();
            var slots = reader.Discover(directory);
            var loadedA = reader.Read(directory, 'A');
            var loadedB = reader.Read(directory, 'B');

            Assert.Equal(['A', 'B'], slots);
            Assert.Equal(19, loadedA.Party.Members[0].CurrentHitPoints);
            Assert.Equal(10, Assert.Single(loadedA.Party.Members[0].Effects).Duration);
            Assert.Equal(9, loadedA.Party.Members[1].CurrentHitPoints);
            Assert.Equal(6, loadedB.Party.Members[1].CurrentHitPoints);
            Assert.All(
                loadedA.Party.Members[0].Spells.Memorized,
                slot => Assert.Null(slot));
            Assert.Equal(5, loadedA.Clock[GameClockUnit.Minute]);
            Assert.Equal(1, loadedA.Clock[GameClockUnit.TenMinutes]);
            Assert.Equal(4, loadedA.Clock[GameClockUnit.Hour]);
            Assert.Contains("completed 255 minutes of rest", output.ToString());
            Assert.Contains("has memorized spell 3", output.ToString());
            Assert.Contains("restored 4 hit points", output.ToString());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static Character CreateCharacter(
        int id,
        string name,
        CharacterClass characterClass) =>
        new(
            new CharacterIdentity(new(id), name, Race.Human, characterClass, 0, 0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };

    private sealed class CompleteRestService : ICampRestService
    {
        public CampRestOutcome Rest(int minutes) => new(minutes, false);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
