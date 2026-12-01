using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampRestCommandTests
{
    [Fact]
    public void RestsForLongestPartyPreparation()
    {
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        first.Spells.SetMemorized(0, new(1), true);
        second.Spells.SetMemorized(0, new(2), true);
        var rest = new RecordingRestService();
        var preparation = new CampSpellPreparation(
        [
            new(new(1), 1),
            new(new(2), 3),
        ]);

        var result = new CampRestCommand(preparation, rest).Execute(new Party([first, second]));

        Assert.Equal(405, result.Minutes);
        Assert.Equal(405, rest.Minutes);
    }

    [Fact]
    public void PropagatesInterruption()
    {
        var rest = new RecordingRestService { Interrupted = true };
        var preparation = new CampSpellPreparation([]);

        var result = new CampRestCommand(preparation, rest).Execute(new Party([CreateCharacter(1)]));

        Assert.True(result.Interrupted);
    }

    [Fact]
    public void InterruptedRestPersistsElapsedPreparation()
    {
        var character = CreateCharacter(1);
        character.Spells.SetMemorized(0, new(1), true);
        var rest = new RecordingRestService { Interrupted = true, ElapsedMinutes = 100 };

        var result = new CampRestCommand(
            new CampSpellPreparation([new(new(1), 1)]),
            rest).Execute(new Party([character]));

        Assert.Equal(100, result.ElapsedMinutes);
        Assert.Equal(100, character.Spells.SpellPreparationElapsedMinutes);
        Assert.True(character.Spells.Memorized[0]!.Pending);
        Assert.Empty(result.Completions);
    }

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(new(id), $"Character {id}", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());

    private sealed class RecordingRestService : ICampRestService
    {
        public int Minutes { get; private set; }
        public bool Interrupted { get; init; }
        public int? ElapsedMinutes { get; init; }

        public CampRestOutcome Rest(int minutes)
        {
            Minutes = minutes;
            return new(ElapsedMinutes ?? (Interrupted ? 0 : minutes), Interrupted);
        }
    }
}
