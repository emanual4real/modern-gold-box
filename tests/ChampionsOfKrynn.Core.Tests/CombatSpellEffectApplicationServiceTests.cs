using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSpellEffectApplicationServiceTests
{
    [Fact]
    public void AppliesTargetsFromLastToFirstAndReplacesPositiveDurationCopy()
    {
        // magic.pas:1144 applies spellTargetCount down to one; fxengine.pas:
        // 1047-1051 replaces an existing positive-duration effect.
        var caster = Combatant(1, Race.Human, CombatSide.Player);
        caster.Character.Progression.SetClassLevel(0, 3);
        var first = Combatant(2);
        var last = Combatant(3);
        last.Character.AddEffect(new(KnownEffectIds.Bless, 1, 9, 0));

        var result = new CombatSpellEffectApplicationService(new FixedRandom(1), Session(caster, first, last))
            .Apply(
                caster,
                new(SpellKind.BlessCleric),
                [first, last],
                targetMessage: "is affected");

        Assert.Equal([last, first], result.Select(application => application.Target));
        Assert.All(result, application => Assert.True(application.Applied));
        Assert.Single(last.Character.Effects);
        Assert.Equal(6, last.Character.Effects[0].Duration);
        Assert.Equal(3, last.Character.Effects[0].Strength);
        Assert.Equal(
            SpellPresentationEventKind.ProjectileAnimation,
            result[1].PresentationEvents![0].Kind);
        Assert.All(
            result,
            application => Assert.Equal(
                SpellPresentationEventKind.TargetMessage,
                application.PresentationEvents!.Last().Kind));
    }

    /// <summary>
    /// magic.pas:1164-1167 adds through AddEffectWithMessage, whose
    /// replacement step (fxengine.pas:1046-1048) looks only at the first
    /// copy HasEffect finds; a duration-0 first copy keeps the timed copy
    /// behind it.
    /// </summary>
    [Fact]
    public void KeepsATimedCopyBehindAZeroDurationCopy()
    {
        var caster = Combatant(1, Race.Human, CombatSide.Player);
        caster.Character.Progression.SetClassLevel(0, 3);
        var target = Combatant(2);
        var permanent = new ActiveEffect(KnownEffectIds.Bless, 0, 9, 0);
        var timed = new ActiveEffect(KnownEffectIds.Bless, 1, 9, 0);
        target.Character.AddEffect(permanent);
        target.Character.AddEffect(timed);

        new CombatSpellEffectApplicationService(new FixedRandom(1), Session(caster, target))
            .Apply(caster, new(SpellKind.BlessCleric), [target], targetMessage: "is affected");

        Assert.Equal(
            [permanent, timed, new ActiveEffect(KnownEffectIds.Bless, 6, 3, 0)],
            target.Character.Effects);
    }

    [Fact]
    public void TheLastPickOfSpells79And81CanBeAffected()
    {
        // DECIDED (user, 2026-12-25): the forced save of magic.pas:1155-1158 is only for a pick past the budget.
        var caster = Combatant(1, Race.Human, CombatSide.Player);
        var first = Combatant(2);
        var last = Combatant(3);

        var result = new CombatSpellEffectApplicationService(
            new FixedRandom(1),
            Session(caster, first, last)).Apply(caster, new(SpellKind.FaerieFire), [first, last]);

        Assert.All(result, application => Assert.True(application.Applied));
        var charmed = new CombatSpellEffectApplicationService(
            new FixedRandom(1),
            Session(caster, first, last)).Apply(caster, new(SpellKind.CharmMonsters), [first, last]);
        Assert.All(charmed, application => Assert.True(application.Applied));
    }

    [Fact]
    public void APickPastTheBudgetIsUnaffected()
    {
        // cbtacts.pas:1170-1171 with magic.pas:1155-1158. Level 1 buys one size-1 creature; the second pick passes it.
        var caster = Combatant(1, Race.Human, CombatSide.Player);
        var first = Combatant(2);
        var second = Combatant(3);
        var session = Session(caster, first, second);
        var selection = CombatSpellTargetSelection.Begin(
            KnownSpellDefinitions.Find(new(SpellKind.FaerieFire))!, caster, computer: false, new FixedRandom(1), casterLevel: 1);
        selection.Offer(first);
        selection.Offer(second);

        var result = new CombatSpellEffectApplicationService(new FixedRandom(1), session)
            .Apply(caster, new(SpellKind.FaerieFire), selection.Targets);

        Assert.False(Assert.Single(result, application => application.Target == second).Applied);
        Assert.True(Assert.Single(result, application => application.Target == first).Applied);
    }

    [Theory]
    [InlineData(23)]
    [InlineData(49)]
    public void MonstersAlwaysSaveAgainstHoldPersonVariants(int spellId)
    {
        // magic.pas:1160-1162 overrides the rolled save for monster targets
        // on spells 23 and 49.
        var monster = Combatant(2, Race.Monster);

        var caster = Combatant(1, Race.Human, CombatSide.Player);

        var result = new CombatSpellEffectApplicationService(
            new FixedRandom(1),
            Session(caster, monster)).Apply(
                caster,
                SpellId.FromChampions((byte)spellId),
                [monster]);

        Assert.True(Assert.Single(result).Saved);
        Assert.False(result[0].Applied);
        Assert.Empty(monster.Character.Effects);
    }

    private static CombatSession Session(params CombatantState[] combatants) =>
        new(combatants, new FixedRandom(1));

    private static CombatantState Combatant(
        int id,
        Race race = Race.Human,
        CombatSide side = CombatSide.Enemy) =>
        new(
            Character(id, race),
            side,
            new(id + 10, 10),
            side == CombatSide.Player);

    private static Character Character(
        int id,
        Race race = Race.Human) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
                race,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
