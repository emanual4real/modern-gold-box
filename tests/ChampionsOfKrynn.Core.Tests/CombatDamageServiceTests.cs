using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;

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

    [Theory]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    [InlineData(106)]
    public void HitPointZeroRemovalEndsActionsForEnabledHandlers(byte id)
    {
        // fxengine.pas:286-287,687-692; effhndlr.pas:734-740,1989-1995,2148-2174,2221.
        // charhlp.pas:1439-1445 clears initiative, spellCast, guarding and movement.
        var defender = CreateDefender(1);
        defender.Initiative = 9;
        defender.Guarding = true;
        defender.Movement = 6;
        defender.CanCast = true;
        defender.Character.AddEffect(new(new(id), 0, 0, 255));

        var result = CombatDamageService.Apply(defender, 1);

        Assert.Equal(0, defender.Initiative);
        Assert.False(defender.Guarding);
        Assert.Equal(0, defender.Movement);
        Assert.True(defender.CanCast);
        Assert.Single(result.EffectsRemoved);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    [InlineData(106)]
    public void HitPointZeroRemovalSkipsDisabledFirstHandler(byte id)
    {
        // fxengine.pas:280-287 removes the first matching node and tests its onRemove.
        var defender = CreateDefender(1);
        defender.Guarding = true;
        defender.Movement = 6;
        defender.Character.AddEffect(new(new(id), 0, 0, 0));
        defender.Character.AddEffect(new(new(id), 0, 0, 1));

        CombatDamageService.Apply(defender, 1);

        Assert.True(defender.Guarding);
        Assert.Equal(6, defender.Movement);
        Assert.Equal(1, Assert.Single(defender.Character.Effects).OnRemove);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void HitPointZeroSilenceRemovalClearsCombatPermissions(bool itemUse, bool cast)
    {
        // effhndlr.pas:916-922 sets itemUseAllowed and castOk to zero on removal.
        var defender = CreateDefender(1);
        defender.ItemUseAllowed = itemUse;
        defender.CanCast = cast;
        defender.Guarding = true;
        defender.Movement = 6;
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 1));

        var result = CombatDamageService.Apply(defender, 1);

        Assert.False(defender.ItemUseAllowed);
        Assert.False(defender.CanCast);
        Assert.True(defender.Guarding);
        Assert.Equal(6, defender.Movement);
        Assert.Equal(KnownEffectIds.Silence, Assert.Single(result.EffectsRemoved));
    }

    [Fact]
    public void HitPointZeroSilenceRemovalUsesFirstNodesOnRemoveFlag()
    {
        // fxengine.pas:280-287 calls only the first matching node when enabled.
        var defender = CreateDefender(1);
        defender.ItemUseAllowed = true;
        defender.CanCast = true;
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 0));
        defender.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 1));

        CombatDamageService.Apply(defender, 1);

        Assert.True(defender.ItemUseAllowed);
        Assert.True(defender.CanCast);
        Assert.Equal(1, Assert.Single(defender.Character.Effects).OnRemove);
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
