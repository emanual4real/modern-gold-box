using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatDamageServiceTests
{
    [Theory]
    [InlineData(10, 3, CreatureStatus.Okay, true, 7, 0)]
    [InlineData(10, 10, CreatureStatus.Unconscious, false, 0, 0)]
    [InlineData(10, 15, CreatureStatus.Dying, false, 0, 5)]
    [InlineData(10, 20, CreatureStatus.Dead, false, 0, 0)]
    public void AppliesPascalDamageStateSequence(
        byte current,
        int damage,
        CreatureStatus expectedStatus,
        bool expectedInPlay,
        byte expectedHp,
        byte expectedOverkill)
    {
        var defender = CreateDefender(current);

        var result = CombatDamageService.Apply(defender, damage);

        Assert.Equal(Math.Min(current, damage), result.Applied);
        Assert.Equal(expectedStatus, defender.Character.Status);
        Assert.Equal(expectedInPlay, defender.Character.InPlay);
        Assert.Equal(expectedHp, defender.Character.CurrentHitPoints);
        Assert.Equal(expectedOverkill, defender.Overkill);
    }

    [Fact]
    public void AnimatedCreatureDiesAtExactlyZero()
    {
        var defender = CreateDefender(10);
        defender.Character.Status = CreatureStatus.Animated;

        CombatDamageService.Apply(defender, 10);

        Assert.Equal(CreatureStatus.Dead, defender.Character.Status);
    }

    [Fact]
    public void InterruptsQueuedSpellUsingFirstMatchRule()
    {
        var defender = CreateDefender(10);
        defender.Character.Spells.SetMemorized(0, new(7));
        defender.Character.Spells.SetMemorized(1, new(7));
        defender.QueuedSpell = new(7);
        defender.CanCast = true;

        CombatDamageService.Apply(defender, 1);

        Assert.Null(defender.QueuedSpell);
        Assert.False(defender.CanCast);
        Assert.Null(defender.Character.Spells.Memorized[0]);
        Assert.NotNull(defender.Character.Spells.Memorized[1]);
    }

    private static CombatantState CreateDefender(byte hitPoints)
    {
        var character = new Character(
            new(
                new(1),
                "Defender",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = hitPoints,
        };
        return new(character, CombatSide.Player, new(0, 0), true);
    }
}
