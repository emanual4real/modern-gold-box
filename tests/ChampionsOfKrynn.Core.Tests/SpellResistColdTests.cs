using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellResistColdTests
{
    [Fact]
    public void CampResistColdUsesTenMinutesPerCasterLevel()
    {
        var caster = Character(1);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            2);
        caster.Spells.SetMemorized(0, new(SpellKind.ResistCold));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(SpellKind.ResistCold));

        Assert.True(result.Succeeded);
        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.ResistCold,
                20,
                2,
                0),
            Assert.Single(caster.Effects));
    }

    [Fact]
    public void CombatResistColdReplacesEffectAndReportsMessage()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var target = Combatant(2, CombatSide.Player, new(2, 1));
        var enemy = Combatant(3, CombatSide.Enemy, new(5, 1));
        var session = Session(caster, target, enemy);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.ResistCold));
        target.Character.AddEffect(new(
            KnownEffectIds.ResistCold,
            1,
            9,
            0));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(
            catalog,
            new FixedRandom(1));
        Assert.True(command.Begin(
            session,
            caster,
            target,
            new(SpellKind.ResistCold)).Delayed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var result = new CombatSpellEffectDispatcher(
            catalog,
            new FixedRandom(1))
            .Dispatch(session, command.Complete(session, caster, target));

        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.ResistCold,
                10,
                1,
                0),
            Assert.Single(target.Character.Effects));
        Assert.Contains(
            "is cold-resistant",
            Assert.Single(
                Assert.Single(result.SideApplications!)
                    .PresentationEvents!)
                .Text);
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
        CombatPosition position) =>
        new(
            Character(id),
            side,
            position,
            side == CombatSide.Player);

    private static Character Character(int id)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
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
        return character;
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
