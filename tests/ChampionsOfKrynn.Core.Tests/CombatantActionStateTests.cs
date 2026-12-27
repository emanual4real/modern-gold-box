using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatantActionStateTests
{
    [Fact]
    public void EndActionsClearsExactPascalFields()
    {
        var combatant = CreateCombatant();
        combatant.Initiative = 7;
        combatant.QueuedSpell = new(SpellKind.CureLightWounds);
        combatant.CanCast = true;
        combatant.Guarding = true;
        combatant.Movement = 6;

        var result = combatant.EndActions();

        Assert.True(result);
        Assert.Equal(0, combatant.Initiative);
        Assert.Null(combatant.QueuedSpell);
        Assert.True(combatant.CanCast);
        Assert.False(combatant.Guarding);
        Assert.Equal(0, combatant.Movement);
    }

    [Fact]
    public void GuardEndsActionsAndSetsGuardUnlessTurned()
    {
        var guarder = CreateCombatant();
        var turned = CreateCombatant();
        guarder.QueuedSpell = new(SpellKind.CureLightWounds);
        turned.QueuedSpell = new(SpellKind.CauseLightWounds);
        turned.Panicked = true;

        Assert.True(guarder.TryGuard());
        Assert.True(guarder.Guarding);
        Assert.True(turned.Guard());
        Assert.False(turned.Guarding);
        Assert.Null(turned.QueuedSpell);
    }

    private static CombatantState CreateCombatant() =>
        new(
            new Character(
                new(
                    new(1),
                    "Actor",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                InPlay = true,
            },
            CombatSide.Player,
            new(0, 0),
            true);
}
