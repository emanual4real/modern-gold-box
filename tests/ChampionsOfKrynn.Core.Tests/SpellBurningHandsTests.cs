using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellBurningHandsTests
{
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 6)]
    public void DamageUsesMemorizedOrItemCasterLevel(
        bool castByItem,
        int expectedDamage)
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var target = Combatant(2, CombatSide.Enemy, new(2, 1));
        var session = Session(caster, target);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            2);
        SpellCastSource? source = null;
        if (castByItem)
        {
            var scroll = new Item(
                new(10),
                "Scroll",
                new(40),
                new ScrollData(
                    new(new(SpellKind.BurningHands), false),
                    new(new(0), false),
                    new(new(0), false)));
            caster.Character.AddItem(scroll);
            source = SpellCastSource.FromItem(scroll);
        }
        else
        {
            caster.Character.Spells.SetMemorized(0, new(SpellKind.BurningHands));
        }

        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var catalog = SourceCombatSpellCatalog.Create();
        var outcome = new CombatSpellCommand(
            catalog,
            new FixedRandom(1))
            .Begin(
                session,
                caster,
                target,
                new(SpellKind.BurningHands),
                source);
        var result = new CombatSpellEffectDispatcher(
            catalog,
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.True(outcome.Completed);
        Assert.Equal(expectedDamage, result.AmountRolled);
        Assert.Equal(expectedDamage, result.AmountApplied);
        Assert.Equal(
            10 - expectedDamage,
            target.Character.CurrentHitPoints);
        if (castByItem)
        {
            Assert.Empty(caster.Character.Inventory);
        }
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
                CharacterClass.Mage,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Intelligence] = new(9, 9);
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
