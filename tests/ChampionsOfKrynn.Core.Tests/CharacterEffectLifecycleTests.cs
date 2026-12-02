using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterEffectLifecycleTests
{
    [Fact]
    public void RemovesOneCopyOfEveryHitPointZeroEffect()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(11), 0, 1, 0));
        character.AddEffect(new(new(11), 0, 1, 0));
        character.AddEffect(new(new(31), 0, 1, 0));

        var removed = character.RemoveHitPointZeroEffects();

        Assert.Equal(new[] { new EffectId(11), new EffectId(31) }, removed);
        Assert.Equal(1, character.Effects.Count(effect => effect.Id == new EffectId(11)));
    }

    [Fact]
    public void PreservesEffectsNotInHitPointZeroList()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));

        var removed = character.RemoveHitPointZeroEffects();

        Assert.Empty(removed);
        Assert.True(character.HasEffect(KnownEffectIds.Poisoned));
    }

    [Theory]
    [InlineData(true, 0xB3, 0)]
    [InlineData(true, 0xB2, 1)]
    [InlineData(false, 0xB3, 1)]
    public void HitPointZeroCleanupRestoresBerserkPlayerSide(bool berserk, byte npc, sbyte expectedHostile)
    {
        // fxengine.pas:693-695: berserk plus npc $B3 sets hostile to player.
        var character = CreateCharacter();
        character.Identity.SetNpc(npc);
        character.Runtime.Hostile = 1;
        if (berserk)
            character.AddEffect(new(KnownEffectIds.Berserk, 0, 1, 0));

        character.RemoveHitPointZeroEffects();

        Assert.Equal(expectedHostile, character.Runtime.Hostile);
    }

    [Fact]
    public void RemovesPostCombatEffectsInSourceOrder()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(31), 0, 1, 0));
        character.AddEffect(new(new(3), 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));

        var removed = character.RemovePostCombatEffects();

        Assert.Equal(new[] { new EffectId(3), new EffectId(31) }, removed);
        Assert.True(character.HasEffect(KnownEffectIds.Poisoned));
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Lifecycle", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
