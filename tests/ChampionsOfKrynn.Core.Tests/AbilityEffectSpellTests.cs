using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class AbilityEffectSpellTests
{
    [Fact]
    public void EnlargeUsesSourceCasterLevelStrengthTable()
    {
        // magic.pas:1255-1279 maps levels 1-11 through the source table.
        var expected = new (byte Strength, byte Exceptional)[]
        {
            (Strength: (byte)18, Exceptional: (byte)0),
            (18, 1),
            (18, 51),
            (18, 76),
            (18, 91),
            (18, 100),
            (19, 0),
            (20, 0),
            (21, 0),
            (22, 0),
            (22, 0),
        };

        for (var level = 1; level <= 11; level++)
        {
            var caster = Character(1);
            caster.Progression.SetClassLevel(
                (int)CharacterClass.Mage,
                checked((sbyte)level));
            var target = Character(2, strength: 3);

            Assert.True(new AbilityEffectSpellService(new FixedRandom(1))
                .ApplyEnlarge(caster, target, inCombat: false));
            var effect = Assert.Single(target.Effects);
            Assert.Equal(KnownEffectIds.StrengthBonusTwelve, effect.Id);
            Assert.Equal((ushort)(level * 10), effect.Duration);
            Assert.Equal(expected[level - 1].Strength,
                target.Abilities[Ability.Strength].Current);
            Assert.Equal(expected[level - 1].Exceptional,
                target.Progression.ExceptionalStrength);
        }
    }

    [Fact]
    public void EnlargeDoesNotApplyWhenStrengthDoesNotImprove()
    {
        var caster = Character(1, mageLevel: 1);
        var target = Character(2, strength: 18);
        target.Progression.BaseExceptionalStrength = 1;
        target.Progression.ExceptionalStrength = 1;

        Assert.False(new AbilityEffectSpellService(new FixedRandom(1))
            .ApplyEnlarge(caster, target, inCombat: false));
        Assert.Empty(target.Effects);
    }

    [Fact]
    public void EnlargeFromAnItemUsesCasterLevelSix()
    {
        var caster = Character(1, mageLevel: 1);
        var target = Character(2, strength: 3);

        Assert.True(new AbilityEffectSpellService(new FixedRandom(1))
            .ApplyEnlarge(
                caster,
                target,
                inCombat: false,
                usedItem: true));

        Assert.Equal(18, target.Abilities[Ability.Strength].Current);
        Assert.Equal(100, target.Progression.ExceptionalStrength);
    }

    [Fact]
    public void ReduceFailsOnSuccessfulSaveAndRemovesEnlargeOtherwise()
    {
        // magic.pas:1282-1296 removes effect 12 only after a failed type-4 save.
        var saved = Character(1, strength: 10);
        saved.AddEffectWithLifecycle(new(
            KnownEffectIds.StrengthBonusTwelve,
            20,
            119,
            1));
        Assert.False(new AbilityEffectSpellService(new FixedRandom(20))
            .ApplyReduce(saved));
        Assert.True(saved.HasEffect(KnownEffectIds.StrengthBonusTwelve));

        var failed = Character(2, strength: 10);
        failed.AddEffectWithLifecycle(new(
            KnownEffectIds.StrengthBonusTwelve,
            20,
            119,
            1));
        Assert.True(new AbilityEffectSpellService(new FixedRandom(1))
            .ApplyReduce(failed));
        Assert.False(failed.HasEffect(KnownEffectIds.StrengthBonusTwelve));
        Assert.Equal(10, failed.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void CampFriendsUsesTwoD4StrengthAndRecalculatesCharisma()
    {
        // magic.pas:1298-1304 rolls 2d4, adds effect 14, then recalculates ability 5.
        var caster = Character(1, mageLevel: 1);
        caster.Spells.SetMemorized(0, new(SpellKind.Friends));
        caster.Abilities[Ability.Charisma] = new(10, 10);

        var result = new CampCastCommand(new FixedRandom(3))
            .Execute(caster, caster, new(SpellKind.Friends));

        Assert.True(result.Succeeded);
        var effect = Assert.Single(caster.Effects);
        Assert.Equal(KnownEffectIds.Friends, effect.Id);
        Assert.Equal(6, effect.Strength);
        Assert.Equal(1, effect.Duration);
        Assert.Equal(16, caster.Abilities[Ability.Charisma].Current);
        Assert.Equal(
            "Character 1 is friendly",
            Assert.Single(
                result.PresentationEvents!,
                presentation =>
                    presentation.Kind ==
                    SpellPresentationEventKind.TargetMessage).Text);
    }

    [Fact]
    public void FriendsReplacesPositiveDurationCopyBeforeRecalculation()
    {
        var caster = Character(1, mageLevel: 2);
        caster.Abilities[Ability.Charisma] = new(10, 10);
        caster.AddEffectWithLifecycle(new(
            KnownEffectIds.Friends,
            1,
            4,
            1));

        var service = new AbilityEffectSpellService(new FixedRandom(2));
        Assert.Equal(4, service.ApplyFriends(
            caster,
            caster,
            inCombat: false));

        var effect = Assert.Single(caster.Effects);
        Assert.Equal(4, effect.Strength);
        Assert.Equal(2, effect.Duration);
        Assert.Equal(14, caster.Abilities[Ability.Charisma].Current);
    }

    [Fact]
    public void CombatEnlargeUsesProductionProfile()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var target = Combatant(2, CombatSide.Player, new(2, 1), 10);
        var session = Session(caster, target);
        var catalog = SourceCombatSpellCatalog.Create();
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Enlarge));

        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var cast = new CombatSpellCommand(catalog, new FixedRandom(1))
            .Begin(session, caster, target, new(SpellKind.Enlarge));
        var result = new CombatSpellEffectDispatcher(catalog, new FixedRandom(1))
            .Dispatch(session, cast);

        Assert.True(result.AmountApplied == 1);
        Assert.Equal(KnownEffectIds.StrengthBonusTwelve, result.EffectApplied);
        Assert.Equal(18, target.Character.Abilities[Ability.Strength].Current);
        Assert.Equal(10, target.Character.Effects.Single().Duration);
    }

    private static CombatSession Session(params CombatantState[] combatants)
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
        CombatPosition position,
        byte strength = 3) =>
        new(
            Character(id, strength: strength),
            side,
            position,
            side == CombatSide.Player);

    [Theory]
    [InlineData(2, false)]
    [InlineData(0, true)]
    public void ReduceSaveReadsCasterAlignmentForProtectionFromEvil(
        sbyte casterAlignment,
        bool reduced)
    {
        // magic.pas:1290 rolls while curChar is the caster; EffProtEvil
        // (effhndlr.pas:809-815) adds 2 when the caster is evil.
        var caster = new Character(
            new CharacterIdentity(new(9), "Caster", Race.Human,
                CharacterClass.Mage, 0, casterAlignment),
            new(),
            new());
        var target = Character(1, strength: 10);
        target.SavingThrows.Set(4, 12);
        target.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));
        target.AddEffectWithLifecycle(new(
            KnownEffectIds.StrengthBonusTwelve,
            20,
            119,
            1));

        Assert.Equal(reduced, new AbilityEffectSpellService(new FixedRandom(10))
            .ApplyReduce(target, caster));
    }

    private static Character Character(
        int id,
        byte strength = 10,
        int mageLevel = 0)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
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
        character.Abilities[Ability.Strength] = new(strength, strength);
        character.Abilities[Ability.Intelligence] = new(12, 12);
        character.Abilities[Ability.Wisdom] = new(12, 12);
        character.Progression.BaseExceptionalStrength = 0;
        character.Progression.ExceptionalStrength = 0;
        if (mageLevel > 0)
        {
            character.Progression.SetClassLevel(
                (int)CharacterClass.Mage,
                checked((sbyte)mageLevel));
        }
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
