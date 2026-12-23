using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class FirstLevelEffectWholeDomainTests
{
    [Fact]
    public void BlessWholeStrengthAndDuplicateDomain()
    {
        // effhndlr.pas:752-756 applies +5 morale and +1 attack once per ID.
        for (var strength = 0; strength <= byte.MaxValue; strength++)
        {
            var character = CreateCharacter();
            character.AddEffectWithLifecycle(
                new(KnownEffectIds.Bless, 100, (byte)strength, 1));
            character.AddEffectWithLifecycle(
                new(KnownEffectIds.Bless, 100, (byte)strength, 1));

            Assert.True(character.HasEffect(KnownEffectIds.Bless));
            Assert.Equal(1,
                new EffectModifierService().GetModifier(
                    character,
                    EffectModifierKind.AttackRoll));

            Assert.True(character.RemoveEffect(KnownEffectIds.Bless));
            Assert.True(character.RemoveEffect(KnownEffectIds.Bless));
            Assert.False(character.HasEffect(KnownEffectIds.Bless));
        }
    }

    [Fact]
    public void CurseWholeStrengthAndDuplicateDomain()
    {
        // effhndlr.pas:758-765 takes 5 morale, floors it at zero, and -1 attack.
        for (var strength = 0; strength <= byte.MaxValue; strength++)
        {
            var character = CreateCharacter();
            character.AddEffectWithLifecycle(
                new(KnownEffectIds.Curse, 100, (byte)strength, 1));
            character.AddEffectWithLifecycle(
                new(KnownEffectIds.Curse, 100, (byte)strength, 1));

            Assert.Equal(-1,
                new EffectModifierService().GetModifier(
                    character,
                    EffectModifierKind.AttackRoll));

            Assert.True(character.RemoveEffect(KnownEffectIds.Curse));
            Assert.True(character.RemoveEffect(KnownEffectIds.Curse));
            Assert.False(character.HasEffect(KnownEffectIds.Curse));
        }
    }

    [Theory]
    [InlineData(8)]
    [InlineData(45)]
    public void ProtectionEvilWholeAlignmentDomain(byte effectId)
    {
        // effhndlr.pas:809-816 gives +2 saves against evil alignments 2/5/8.
        for (var alignment = (int)sbyte.MinValue;
             alignment <= sbyte.MaxValue;
             alignment++)
        {
            var character = CreateCharacter();
            var opposing = CreateCharacter((sbyte)alignment);
            character.AddEffectWithLifecycle(
                new(EffectId.FromChampions((byte)effectId), 100, 1, 1));

            var modifier = new EffectModifierService().GetModifier(
                character,
                EffectModifierKind.SavingThrow,
                null,
                opposing);

            Assert.Equal(
                alignment is 2 or 5 or 8 ? 2 : 0,
                modifier);
            Assert.True(character.RemoveEffect(EffectId.FromChampions((byte)effectId)));
        }
    }

    [Theory]
    [InlineData(9)]
    [InlineData(46)]
    public void ProtectionGoodWholeAlignmentDomain(byte effectId)
    {
        // effhndlr.pas:818-825 gives +2 saves against good alignments 0/3/6.
        for (var alignment = (int)sbyte.MinValue;
             alignment <= sbyte.MaxValue;
             alignment++)
        {
            var character = CreateCharacter();
            var opposing = CreateCharacter((sbyte)alignment);
            character.AddEffectWithLifecycle(
                new(EffectId.FromChampions((byte)effectId), 100, 1, 1));

            var modifier = new EffectModifierService().GetModifier(
                character,
                EffectModifierKind.SavingThrow,
                null,
                opposing);

            Assert.Equal(
                alignment is 0 or 3 or 6 ? 2 : 0,
                modifier);
            Assert.True(character.RemoveEffect(EffectId.FromChampions((byte)effectId)));
        }
    }

    [Fact]
    public void ResistColdWholeDamageAndStrengthDomain()
    {
        // effhndlr.pas:827-832 halves cold damage and adds 3 to cold saves.
        for (var strength = 0; strength <= byte.MaxValue; strength++)
        {
            var character = CreateCharacter();
            character.AddEffectWithLifecycle(
                new(new(EffectKind.ResistCold), 100, (byte)strength, 1));

            Assert.Equal(3,
                new EffectModifierService().GetElementalSaveModifier(
                    character,
                    DamageElement.Cold));

            for (var damage = 0; damage <= byte.MaxValue; damage++)
            {
                Assert.Equal(damage / 2,
                    new EffectModifierService().ModifyDamage(
                        character,
                        damage,
                        1,
                        DamageElement.Cold,
                        false));
            }

            Assert.True(character.RemoveEffect(new(EffectKind.ResistCold)));
        }
    }

    [Fact]
    public void CharmWholeStrengthAndHostileDomain()
    {
        // effhndlr.pas:835-853 applies then removes saved side state.
        for (var originalStrength = 0;
             originalStrength <= byte.MaxValue;
             originalStrength++)
        {
            for (var hostile = (int)sbyte.MinValue;
                 hostile <= sbyte.MaxValue;
                 hostile++)
            {
                var character = CreateCharacter();
                character.Identity.SetNpc(0);
                character.Runtime.Hostile = (sbyte)hostile;
                var node = new ActiveEffect(
                    KnownEffectIds.Charm,
                    100,
                    (byte)originalStrength,
                    1);

                Assert.True(character.AddEffectWithLifecycle(node));

                var applied = character.Effects.First(
                    effect => effect.Id == KnownEffectIds.Charm);
                if ((originalStrength & 0x20) == 0)
                {
                    var marked = unchecked((byte)(
                        originalStrength + 0x20 +
                        hostile * 64));
                    Assert.Equal(marked, applied.Strength);
                    Assert.Equal((sbyte)(marked / 128), character.Runtime.Hostile);
                    Assert.Equal(1, character.Runtime.QuickFight);
                    Assert.Equal(0xB3, character.Identity.Npc);
                    Assert.Equal(100, character.Runtime.Morale);
                }
                else
                {
                    Assert.Equal(originalStrength, applied.Strength);
                }

                Assert.True(character.RemoveEffect(KnownEffectIds.Charm));
                Assert.Equal(
                    (applied.Strength & 0x40) / 64,
                    character.Runtime.Hostile);
                Assert.Equal(0, character.Runtime.QuickFight);
            }
        }
    }

    [Fact]
    public void FriendsWholeCharismaAndStrengthDomain()
    {
        // magic.pas:1298-1304 strength is 2d4; effhndlr.pas:877 is no-op
        // for OnApply, but fxengine.pas:300-303 recalculates Charisma on removal.
        for (var baseCharisma = 0;
             baseCharisma <= byte.MaxValue;
             baseCharisma++)
        {
            for (var strength = 0;
                 strength <= byte.MaxValue;
                 strength++)
            {
                var character = CreateCharacter();
                character.Abilities[Ability.Charisma] =
                    new((byte)baseCharisma, (byte)baseCharisma);
                character.AddEffectWithLifecycle(
                    new(KnownEffectIds.Friends, 100, (byte)strength, 1));

                Assert.Equal(
                    unchecked((byte)(baseCharisma + strength)),
                    character.Abilities[Ability.Charisma].Current);

                Assert.True(character.RemoveEffect(KnownEffectIds.Friends));
                Assert.Equal(
                    baseCharisma,
                    character.Abilities[Ability.Charisma].Current);
            }
        }
    }

    [Fact]
    public void EnlargeWholeBaseAndEncodedStrengthDomain()
    {
        // magic.pas:1255-1280 and effhndlr.pas:858 leave Strength to
        // fxengine.pas:765-932; 12 is the Enlarge encoded-strength effect.
        for (var baseStrength = 0;
             baseStrength <= byte.MaxValue;
             baseStrength++)
        {
            for (var encoded = 0; encoded <= byte.MaxValue; encoded++)
            {
                var character = CreateCharacter();
                character.Abilities[Ability.Strength] =
                    new((byte)baseStrength, (byte)baseStrength);
                character.Progression.BaseExceptionalStrength = 0;
                character.Progression.ExceptionalStrength = 0;

                character.AddEffectWithLifecycle(
                    new(KnownEffectIds.StrengthBonusTwelve,
                        100,
                        (byte)encoded,
                        1));

                var value = encoded & 0x7F;
                var expectedExceptional = 0;
                int expected;
                if (value <= 101)
                {
                    var exceptional = unchecked((byte)(value - 1));
                    if (exceptional > 0 || baseStrength < 18)
                    {
                        expected = 18;
                        expectedExceptional = exceptional;
                    }
                    else
                    {
                        expected = baseStrength;
                    }
                }
                else
                {
                    var candidate = value - 100;
                    expected = candidate > baseStrength
                        ? candidate
                        : baseStrength;
                }

                Assert.Equal(expected,
                    character.Abilities[Ability.Strength].Current);
                Assert.Equal(expectedExceptional,
                    character.Progression.ExceptionalStrength);

                Assert.True(
                    character.RemoveEffect(
                        KnownEffectIds.StrengthBonusTwelve));
                Assert.Equal(baseStrength,
                    character.Abilities[Ability.Strength].Current);
                Assert.Equal(0,
                    character.Progression.ExceptionalStrength);
            }
        }
    }

    [Fact]
    public void ShieldWholeDefenseFloorDomain()
    {
        // effhndlr.pas:894-895 sets a stored acCur[0] below 57 to 57.
        // Every stored byte 0..255 is decoded as 60 - acCur[0].
        for (var stored = 0; stored <= byte.MaxValue; stored++)
        {
            var initial = 60 - stored;
            var character = CreateCharacter();
            character.Runtime.FrontArmorClass = initial;
            character.AddEffectWithLifecycle(
                new(new(EffectKind.Shield), 100, 1, 1));

            Assert.Equal(
                stored < 57 ? 3 : initial,
                character.Runtime.FrontArmorClass);

            Assert.True(character.RemoveEffect(new(EffectKind.Shield)));
        }
    }

    private static Character CreateCharacter(sbyte alignment = 0) =>
        new(
            new CharacterIdentity(
                new(1),
                "WholeDomain",
                Race.Human,
                CharacterClass.Fighter,
                0,
                alignment),
            new(),
            new());
}
