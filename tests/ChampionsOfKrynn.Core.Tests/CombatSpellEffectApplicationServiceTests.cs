using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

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

        var result = new CombatSpellEffectApplicationService(new FixedRandom(1))
            .Apply(
                caster,
                new(1),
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

    [Fact]
    public void FirstReverseTargetAlwaysSavesAgainstSpells79And81()
    {
        // magic.pas:1155-1158 forces the last-listed target to save before
        // reversing through the list.
        var caster = Combatant(1, Race.Human, CombatSide.Player);
        var first = Combatant(2);
        var last = Combatant(3);

        var result = new CombatSpellEffectApplicationService(
            new FixedRandom(1)).Apply(caster, new(79), [first, last]);

        Assert.True(result[0].Saved);
        Assert.False(result[0].Applied);
        Assert.False(result[1].Saved);
        Assert.True(result[1].Applied);
    }

    [Theory]
    [InlineData(23)]
    [InlineData(49)]
    public void MonstersAlwaysSaveAgainstHoldPersonVariants(int spellId)
    {
        // magic.pas:1160-1162 overrides the rolled save for monster targets
        // on spells 23 and 49.
        var monster = Combatant(2, Race.Monster);

        var result = new CombatSpellEffectApplicationService(
            new FixedRandom(1)).Apply(
                Combatant(1, Race.Human, CombatSide.Player),
                new((byte)spellId),
                [monster]);

        Assert.True(Assert.Single(result).Saved);
        Assert.False(result[0].Applied);
        Assert.Empty(monster.Character.Effects);
    }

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
