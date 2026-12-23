using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampMemorizeCommandTests
{
    private readonly CampMemorizeCommand command = new(
    [
        new(new(SpellKind.BlessCleric), 1, 0),
        new(new(SpellKind.Curse), 2, 3),
    ]);

    [Fact]
    public void MemorizesPendingSpellAndSortsSlots()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 1, 2);
        character.Spells.SetMemorized(0, new(SpellKind.Curse), true);

        var result = command.Execute(character, new(SpellKind.BlessCleric));

        Assert.True(result.Succeeded);
        var nonEmpty = character.Spells.Memorized.Where(spell => spell is not null).ToArray();
        Assert.Equal([1, 2], nonEmpty.Select(spell => (int)spell!.Spell.ChampionsNumber));
        Assert.All(nonEmpty, spell => Assert.True(spell!.Pending));
    }

    [Fact]
    public void RejectsSelectionWithoutAvailableSlot()
    {
        var character = CreateCharacter();

        var result = command.Execute(character, new(SpellKind.BlessCleric));

        Assert.False(result.Succeeded);
        Assert.Contains("No spell slot", result.FailureReason);
    }

    [Fact]
    public void MagicUserBonusCanBypassOrdinarySlotAllowance()
    {
        var character = CreateCharacter();

        var result = command.Execute(character, new(SpellKind.Curse), useMagicUserBonus: true);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void RejectsUnknownSpell()
    {
        var result = command.Execute(CreateCharacter(), new(SpellKind.Spell99));

        Assert.False(result.Succeeded);
        Assert.Contains("Unknown spell", result.FailureReason);
    }

    [Fact]
    public void RejectsCampUnsupportedSpellDefinition()
    {
        var command = new CampMemorizeCommand([new SpellDefinition(new(SpellKind.AnimateDead), 7, 4)]);

        var result = command.Execute(CreateCharacter(), new(SpellKind.AnimateDead));

        Assert.False(result.Succeeded);
        Assert.Contains("cannot be memorized", result.FailureReason);
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0);
        return new(identity, new(), new());
    }
}
