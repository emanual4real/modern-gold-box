using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampSessionSpellTests
{
    [Fact]
    public void EnterAndExitKeepPendingSpellsToMemorize()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric), true);
        var session = new CampSession(new Party([character]));

        session.Enter();
        Assert.True(character.Spells.Memorized[0]!.Pending);
        character.Spells.SetMemorized(0, new(SpellKind.Curse), true);
        session.Exit();

        Assert.True(character.Spells.Memorized[0]!.Pending);
        Assert.False(session.IsActive);
    }

    private static CampSession CreateSession() => new(new Party([CreateCharacter()]));

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
