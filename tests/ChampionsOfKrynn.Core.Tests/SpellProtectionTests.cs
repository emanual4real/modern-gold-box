using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellProtectionTests
{
    [Fact]
    public void CampProtectionAppliesEffectEightAtSourceDuration()
    {
        var caster = Character(1);
        var target = Character(2);
        caster.Spells.SetMemorized(0, new(SpellKind.ProtectionFromEvil));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.ProtectionFromEvil));

        Assert.True(result.Succeeded);
        Assert.Equal(
            new ActiveEffect(new(EffectKind.ProtectionFromEvil), 3, 1, 0),
            Assert.Single(target.Effects));
    }

    /// <summary>
    /// The camp cast goes through ResolveSpell and AddEffectWithMessage
    /// too (magic.pas:1222-1225, fxengine.pas:1046-1048): only a timed
    /// first copy is replaced, so one behind a duration-0 copy stays.
    /// </summary>
    [Fact]
    public void CampProtectionKeepsATimedCopyBehindAZeroDurationCopy()
    {
        var caster = Character(1);
        var target = Character(2);
        var permanent = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 0, 9, 0);
        var timed = new ActiveEffect(new(EffectKind.ProtectionFromEvil), 1, 9, 0);
        target.AddEffect(permanent);
        target.AddEffect(timed);
        caster.Spells.SetMemorized(0, new(SpellKind.ProtectionFromEvil));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, target, new(SpellKind.ProtectionFromEvil));

        Assert.True(result.Succeeded);
        Assert.Equal(
            [permanent, timed, new ActiveEffect(new(EffectKind.ProtectionFromEvil), 3, 1, 0)],
            target.Effects);
    }

    [Fact]
    public void CombatProtectionReplacesExistingEffectAndUsesMessage()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var target = Combatant(2, CombatSide.Player, new(2, 1));
        var enemy = Combatant(3, CombatSide.Enemy, new(5, 1));
        var session = Session(caster, target, enemy);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.ProtectionFromEvil));
        target.Character.AddEffect(new(new(EffectKind.ProtectionFromEvil), 1, 9, 0));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var catalog = SourceCombatSpellCatalog.Create();
        var command = new CombatSpellCommand(
            catalog,
            new FixedRandom(1));
        var begun = command.Begin(
            session,
            caster,
            target,
            new(SpellKind.ProtectionFromEvil));
        Assert.True(begun.Delayed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var result = new CombatSpellEffectDispatcher(
            catalog,
            new FixedRandom(1))
            .Dispatch(session, command.Complete(session, caster, target));

        Assert.Equal(1, result.AmountApplied);
        Assert.Equal(
            new ActiveEffect(new(EffectKind.ProtectionFromEvil), 3, 1, 0),
            Assert.Single(target.Character.Effects));
        Assert.Contains(
            "is protected",
            Assert.Single(
                Assert.Single(result.SideApplications!)
                    .PresentationEvents!)
                .Text);
    }

    [Fact]
    public void SourceCatalogIncludesAllProtectionAliases()
    {
        var catalog = SourceCombatSpellCatalog.Create();

        Assert.All(
            new[] { 6, 7, 16, 17, 52, 53, 69, 101 },
            id =>
            {
                var profile = catalog.Get(SpellId.FromChampions((byte)id));
                Assert.Equal(
                    CombatSpellTargetMode.ResolvedSingle,
                    profile.TargetMode);
                Assert.Equal("is protected", profile.EffectMessage);
            });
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
        character.Abilities[Ability.Intelligence] = new(9, 9);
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
