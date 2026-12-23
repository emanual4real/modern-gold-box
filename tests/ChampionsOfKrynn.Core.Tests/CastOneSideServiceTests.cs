using Krynn.Core.Characters;
using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CastOneSideServiceTests
{
    [Fact]
    public void BlessTargetsFriendlySideExceptTargetsAdjacentToEnemies()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var distantAlly = Combatant(2, CombatSide.Player, new(5, 1));
        var engagedAlly = Combatant(3, CombatSide.Player, new(2, 1));
        var enemy = Combatant(4, CombatSide.Enemy, new(3, 1));
        var session = Session(caster, distantAlly, engagedAlly, enemy);

        var applications = new CastOneSideService(new FixedRandom(1))
            .Apply(
                session,
                caster,
                new(SpellKind.BlessCleric),
                "is Blessed");

        Assert.Equal(2, applications.Count);
        Assert.Contains(
            applications,
            application => ReferenceEquals(application.Target, caster));
        Assert.Contains(
            applications,
            application => ReferenceEquals(
                application.Target,
                distantAlly));
        Assert.DoesNotContain(
            engagedAlly.Character.Effects,
            effect => effect.Id == KnownEffectIds.Bless);
    }

    [Fact]
    public void CurseTargetsOnlyEnemySide()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(2, 1));
        var firstEnemy = Combatant(3, CombatSide.Enemy, new(3, 1));
        var secondEnemy = Combatant(4, CombatSide.Enemy, new(4, 1));
        var session = Session(
            caster,
            ally,
            firstEnemy,
            secondEnemy);

        var applications = new CastOneSideService(new FixedRandom(1))
            .Apply(
                session,
                caster,
                new(SpellKind.Curse),
                "is Cursed");

        Assert.Equal(
            [firstEnemy, secondEnemy],
            applications.Select(application => application.Target));
        Assert.Empty(ally.Character.Effects);
    }

    [Fact]
    public void SourceCatalogProvidesBlessAliasesAndCurse()
    {
        var catalog = SourceCombatSpellCatalog.Create();

        Assert.Equal(new SpellId(SpellKind.BlessCleric), catalog.Get(new(SpellKind.BlessCleric)).Spell);
        Assert.Equal(new SpellId(SpellKind.Curse), catalog.Get(new(SpellKind.Curse)).Spell);
        Assert.Equal(KnownEffectIds.Bless, catalog.Get(new(KrynnSpells.BlessGift)).Effect);
        Assert.Equal(
            CombatSpellTargetMode.OneSide,
            catalog.Get(new(SpellKind.BlessCleric)).TargetMode);
    }

    [Fact]
    public void ProductionCastDispatchAppliesBlessAcrossSelectedSide()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(4, 1));
        var enemy = Combatant(3, CombatSide.Enemy, new(10, 1));
        var session = Session(caster, ally, enemy);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1));
        var begun = command.Begin(
            session,
            caster,
            caster,
            new(SpellKind.BlessCleric));
        Assert.True(begun.Delayed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var cast = command.Complete(session, caster, caster);

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1))
            .Dispatch(session, cast);

        Assert.Equal(2, result.SideApplications!.Count);
        Assert.All(result.SideApplications, application =>
            Assert.Equal(
                KnownEffectIds.Bless,
                application.Effect));
        Assert.True(caster.Character.HasEffect(KnownEffectIds.Bless));
        Assert.True(ally.Character.HasEffect(KnownEffectIds.Bless));
        Assert.False(enemy.Character.HasEffect(KnownEffectIds.Bless));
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
