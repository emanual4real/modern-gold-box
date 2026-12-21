using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KnockCommandTests
{
    [Fact]
    public void ConsumesFirstNonPendingKnockWithoutSortingSlots()
    {
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        first.Spells.SetMemorized(1, new(31), pending: true);
        first.Spells.SetMemorized(4, new(31));
        first.Spells.SetMemorized(5, new(2));
        second.Spells.SetMemorized(0, new(31));
        var command = new KnockCommand();

        var result = command.Execute(new([first, second]));

        Assert.True(result.Opened);
        Assert.Equal(first.Identity.Id, result.Caster);
        Assert.Equal((byte)4, result.Slot);
        Assert.Equal(new MemorizedSpell(new(31), true), first.Spells.Memorized[4]);
        Assert.Equal(new MemorizedSpell(new(2), false), first.Spells.Memorized[5]);
        Assert.NotNull(second.Spells.Memorized[0]);
    }

    [Fact]
    public void FailsWithoutAvailableKnock()
    {
        var character = CreateCharacter(1);
        character.Spells.SetMemorized(0, new(31), pending: true);

        var result = new KnockCommand().Execute(new([character]));

        Assert.False(result.Opened);
        Assert.Null(result.Caster);
        Assert.NotNull(character.Spells.Memorized[0]);
    }

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Mage {id}",
                Race.Human,
                CharacterClass.Mage,
                0,
                0),
            new(),
            new());
}
