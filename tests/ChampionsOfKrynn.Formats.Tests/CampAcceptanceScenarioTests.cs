using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CampAcceptanceScenarioTests
{
    [Fact]
    public void RestCastAndMultipleSaveSlotsRoundTrip()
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
            caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
            var session = new CampSession(new Party([caster, target]));
            // camp.pas:418-427 and gametime.pas:505-545: the stepped rest
            // completes the pending spell on its last five-minute step.
            var rest = CampRestProcess.BeginSpellPreparation(
                session,
                new CampSpellPreparation(KnownSpellDefinitions.All),
                new FixedRandom(4));
            while (rest.Active)
            {
                rest.Step();
            }

            var castResult = new CampCastCommand(new FixedRandom(4))
                .Execute(caster, target, new(SpellKind.CureLightWounds));
            Assert.True(
                castResult.Succeeded,
                castResult.FailureReason);
            new PartySaveService(directory).Save(session, 'A', overwrite: false);
            target.CurrentHitPoints = 6;
            new PartySaveService(directory).Save(session, 'B', overwrite: false);

            var reader = new PartySaveReader();
            var slots = reader.Discover(directory);
            var loadedA = reader.Read(directory, 'A');
            var loadedB = reader.Read(directory, 'B');

            Assert.Equal(['A', 'B'], slots);
            Assert.Equal(19, loadedA.Party.Members[0].CurrentHitPoints);
            Assert.Equal(10, Assert.Single(loadedA.Party.Members[0].Effects).Duration);
            Assert.Equal(9, loadedA.Party.Members[1].CurrentHitPoints);
            Assert.Equal(6, loadedB.Party.Members[1].CurrentHitPoints);
            Assert.Equal(
                new MemorizedSpell(new(SpellKind.CureLightWounds), true),
                loadedA.Party.Members[0].Spells.Memorized[0]);
            Assert.Equal(5, loadedA.Clock[GameClockUnit.Minute]);
            Assert.Equal(1, loadedA.Clock[GameClockUnit.TenMinutes]);
            Assert.Equal(4, loadedA.Clock[GameClockUnit.Hour]);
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

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
