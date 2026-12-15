using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatYellCommandTests
{
    // fxengine.pas:230-243 YellTaunt: every opposing creature that is
    // okay, has Intelligence above 3, is not helpless and fails save 4
    // gets AddEffectWithMessage(p, 91, ..., 'wants to kill ' + name), in
    // creature list order. The yeller and its own side print nothing.
    [Fact]
    public void RecordsWantsToKillForEachTauntedCreatureInListOrder()
    {
        var yeller = CreateCombatant(1, "Tas", 0, 10);
        var ally = CreateCombatant(2, "Ally", 0, 10);
        var first = CreateCombatant(3, "Draconian", 1, 10);
        var dull = CreateCombatant(4, "Ooze", 1, 3);
        var second = CreateCombatant(5, "Hobgoblin", 1, 10);
        var session = new CombatSession(
            [yeller, ally, first, dull, second],
            new FixedRandom(1));

        var result = new CombatYellCommand(
            new SavingThrowService(new FixedRandom(1)))
            .Execute(session, yeller);

        Assert.Equal(
            [Id(first), Id(second)],
            result.Taunted);
        Assert.Equal(
            [
                new CombatEffectMessageEvent(Id(first), "wants to kill Tas"),
                new CombatEffectMessageEvent(Id(second), "wants to kill Tas"),
            ],
            session.TakeEvents());
        Assert.Equal(Id(yeller), first.Target);
        Assert.Equal(Id(yeller), second.Target);
        Assert.Null(dull.Target);
        Assert.True(first.Character.HasEffect(KnownEffectIds.Taunted));
        Assert.False(ally.Character.HasEffect(KnownEffectIds.Taunted));
    }

    private static CharacterId Id(CombatantState combatant) =>
        combatant.Character.Identity.Id;

    private static CombatantState CreateCombatant(
        int id,
        string name,
        sbyte hostile,
        byte intelligence)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
            Progression = new() { MovementBase = 12 },
        };
        character.Runtime.Hostile = hostile;
        character.Abilities[Ability.Intelligence] =
            new(intelligence, intelligence);
        var side = hostile == 0 ? CombatSide.Player : CombatSide.Enemy;
        return new(
            character,
            side,
            new(id, 1),
            side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
