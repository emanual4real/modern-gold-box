using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellCauseLightWoundsTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(20, 8)]
    public void FixedRangeAttackControlsOneD8Damage(
        int randomValue,
        int expectedDamage)
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var target = Combatant(2, CombatSide.Enemy, new(2, 1));
        var session = Session(caster, target);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.CauseLightWounds));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(
            catalog,
            new FixedRandom(randomValue));
        var begun = command.Begin(
            session,
            caster,
            target,
            new(SpellKind.CauseLightWounds));
        Assert.True(begun.Delayed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var outcome = command.Complete(session, caster, target);
        var result = new CombatSpellEffectDispatcher(
            catalog,
            new FixedRandom(randomValue))
            .Dispatch(session, outcome);

        Assert.Equal(expectedDamage, result.AmountApplied);
        Assert.Equal(10 - expectedDamage, target.Character.CurrentHitPoints);
        Assert.Equal(
            expectedDamage == 0,
            Assert.Single(result.SideApplications!).Saved);
    }

    private static CombatSession Session(
        params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Combatant {id}",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
