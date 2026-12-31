using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclCurrentCharacterWindowTests
{
    // eclmenu.pas:SpecialReadZ1, lines 521-535, over every status value
    // c_status.pas declares.
    [Theory]
    [InlineData(CreatureStatus.Okay, 1)]
    [InlineData(CreatureStatus.Animated, 0)]
    [InlineData(CreatureStatus.Running, 6)]
    [InlineData(CreatureStatus.Unconscious, 5)]
    [InlineData(CreatureStatus.Dying, 4)]
    [InlineData(CreatureStatus.Dead, 3)]
    [InlineData(CreatureStatus.Stoned, 7)]
    [InlineData(CreatureStatus.Gone, 2)]
    [InlineData(CreatureStatus.Removed, 0)]
    [InlineData(CreatureStatus.Exploded, 0)]
    public void StatusReadsTheScriptStatusCode(
        CreatureStatus status,
        ushort expected)
    {
        var character = CreateCharacter(1);
        character.Status = status;
        var window = new EclCurrentCharacterWindow(new([character]));

        Assert.True(window.TryRead(0x100, out var value));
        Assert.Equal(expected, value);
    }

    [Fact]
    public void StatusReadsZeroAfterACharacterIsNotFound()
    {
        // eclmenu.pas:SpecialReadZ1, lines 522-523.
        var window = new EclCurrentCharacterWindow(
            new([CreateCharacter(1)]))
        {
            CharacterNotFound = true,
        };

        Assert.True(window.TryRead(0x100, out var value));
        Assert.Equal(0, value);
    }

    [Fact]
    public void EveryCoinWordReadsAndWritesItsCoin()
    {
        // eclmenu.pas:SpecialReadZ1, lines 506-510, and SpecialWriteZ1,
        // lines 595-599: $BB..$C3 in steps of two are coinsA[0..4].
        var character = CreateCharacter(1);
        character.Money = new(1, 2, 3, 4, 5, 6, 7);
        var window = new EclCurrentCharacterWindow(new([character]));
        (ushort Offset, CoinType Coin)[] coins =
        [
            (0xBB, CoinType.Silver),
            (0xBD, CoinType.Copper),
            (0xBF, CoinType.Bronze),
            (0xC1, CoinType.Platinum),
            (0xC3, CoinType.Steel),
        ];

        foreach (var (offset, coin) in coins)
        {
            Assert.True(window.TryRead(offset, out var value));
            Assert.Equal(character.Money[coin], value);
            window.Write(offset, 1_000);
            Assert.Equal(1_000, character.Money[coin]);
        }

        // Gems and jewelry (coinsA[5..6]) have no zone-1 word.
        Assert.Equal(6, character.Money.Gems);
        Assert.Equal(7, character.Money.Jewelry);
    }

    [Fact]
    public void WordsBetweenTheCoinsStayOrdinaryZoneWords()
    {
        var character = CreateCharacter(1);
        character.Money = new(1, 2, 3, 4, 5, 6, 7);
        var window = new EclCurrentCharacterWindow(new([character]));

        for (ushort offset = 0xBC; offset <= 0xC2; offset += 2)
        {
            Assert.False(window.TryRead(offset, out _));
            window.Write(offset, 99);
        }
        Assert.False(window.TryRead(0xC5, out _));
        Assert.Equal(new Money(1, 2, 3, 4, 5, 6, 7), character.Money);
    }

    [Fact]
    public void ReadsAbilitiesHitPointsAndPartyPosition()
    {
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        second.Abilities[Ability.Intelligence] = new(9, 11);
        second.Abilities[Ability.Constitution] = new(9, 13);
        second.Abilities[Ability.Charisma] = new(9, 17);
        second.MaximumHitPoints = 30;
        second.CurrentHitPoints = 12;
        var party = new Party([first, second]);
        party.TrySelectIndex(1);
        var window = new EclCurrentCharacterWindow(party);

        Assert.True(window.TryRead(0x15, out var intelligence));
        Assert.True(window.TryRead(0x18, out var constitution));
        Assert.True(window.TryRead(0x19, out var charisma));
        Assert.True(window.TryRead(0x76, out var maximum));
        Assert.True(window.TryRead(0x119, out var current));
        Assert.True(window.TryRead(0x2B1, out var position));
        Assert.True(window.TryRead(0x2B4, out var alias));

        Assert.Equal(11, intelligence);
        Assert.Equal(13, constitution);
        Assert.Equal(17, charisma);
        Assert.Equal(30, maximum);
        Assert.Equal(12, current);
        Assert.Equal(1, position);
        Assert.Equal(1, alias);
    }

    [Fact]
    public void HitPointWritesTruncateToTheByteField()
    {
        // eclmenu.pas:SpecialWriteZ1, line 624, stores a Word into the Byte
        // hpCur; TPC.CFG compiles with $R-, so it truncates.
        var character = CreateCharacter(1);
        var window = new EclCurrentCharacterWindow(new([character]));

        window.Write(0x119, 0x0105);

        Assert.Equal(5, character.CurrentHitPoints);
    }

    [Theory]
    [InlineData((ushort)0, false)]
    [InlineData((ushort)1, true)]
    [InlineData((ushort)2, false)]
    public void OnlyStatusOneRevivesTheCharacter(
        ushort written,
        bool revived)
    {
        // eclmenu.pas:SpecialWriteZ1, lines 602-608.
        var character = CreateCharacter(1);
        character.Status = CreatureStatus.Dead;
        character.InPlay = false;
        var window = new EclCurrentCharacterWindow(new([character]));

        window.Write(0x100, written);

        Assert.Equal(
            revived ? CreatureStatus.Okay : CreatureStatus.Dead,
            character.Status);
        Assert.Equal(revived, character.InPlay);
    }

    [Fact]
    public void AnEmptyPartyLeavesZoneOneOrdinary()
    {
        var window = new EclCurrentCharacterWindow(new());

        Assert.False(window.TryRead(0xC3, out _));
        window.Write(0xC3, 5);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(0x100, false)]
    public void ZeroAtTheNameOffsetSetsCharacterNameCleared(
        ushort value,
        bool expected)
    {
        // eclmenu.pas:SpecialWriteZ1, lines 584-585: only a 0 at zone-1
        // offset 0 sets charNameCleared; it does not read curChar, so an
        // empty party sets it too.
        var window = new EclCurrentCharacterWindow(new([]));

        window.Write(0, value);

        Assert.Equal(expected, window.CharacterNameCleared);
    }

    [Fact]
    public void NonzeroAtTheNameOffsetKeepsCharacterNameCleared()
    {
        // eclmenu.pas:SpecialWriteZ1, line 585 sets the flag and never
        // clears it.
        var window = new EclCurrentCharacterWindow(new([CreateCharacter(1)]));

        window.Write(0, 0);
        window.Write(0, 0x41);

        Assert.True(window.CharacterNameCleared);
    }

    [Fact]
    public void KnightOrderAndLevelAreReadForTheTithe()
    {
        // eclmenu.pas:SpecialReadZ1, lines 495 and 515.
        var knight = new Character(
            new CharacterIdentity(
                new(1),
                "Sturm",
                Race.Human,
                CharacterClass.Knight,
                0,
                0)
            {
                KnightOrder = 2,
            },
            new(),
            new());
        knight.Progression.SetClassLevel(7, 4);
        var window = new EclCurrentCharacterWindow(new([knight]));

        Assert.True(window.TryRead(0x61, out var order));
        Assert.Equal(2, order);
        Assert.True(window.TryRead(0xCD, out var level));
        Assert.Equal(4, level);
    }

    [Fact]
    public void AStringReadAtTheZoneBaseIsTheCurrentName()
    {
        // eclmenu.pas, lines 897-898.
        var memory = new GbvmMemory
        {
            CharacterWindow =
                new EclCurrentCharacterWindow(new([CreateCharacter(1)])),
        };

        Assert.Equal("Member 1", memory.ReadString(GbvmMemory.Zone1Base));
    }

    [Fact]
    public void CharacterFieldsReadAsTheScriptWords()
    {
        // eclmenu.pas:SpecialReadZ1, lines 490-564.
        var character = CreateCharacter(1);
        character.Progression.SetClassLevel(2, 5);
        character.SavingThrows.Set(1, 13);
        character.Runtime.SetThiefSkill(0, 30);
        character.Runtime.SetThiefSkill(7, 80);
        character.Abilities[Ability.Charisma] = new(16, 16);
        var window = new EclCurrentCharacterWindow(new([character]));
        (ushort Offset, ushort Expected)[] fields =
        [
            (0x72, 6), (0x73, 2), (0x9B, 13), (0xA5, 30), (0xAC, 80),
            (0xCC, 5), (0x2CF, 50),
        ];

        foreach (var (offset, expected) in fields)
        {
            Assert.True(window.TryRead(offset, out var value));
            Assert.Equal(expected, value);
        }
    }

    [Fact]
    public void CharacterFieldWritesChangeTheCharacter()
    {
        // eclmenu.pas:SpecialWriteZ1, lines 586-618.
        var character = CreateCharacter(1);
        var window = new EclCurrentCharacterWindow(new([character]));

        window.Write(0x21, 0x8F);
        window.Write(0xB8, 0xB3);
        window.Write(0xF7, 1_000);
        window.Write(0x10C, 0x81);

        Assert.Equal(new(new(SpellKind.MagicMissile), true), character.Spells.Memorized[1]);
        Assert.Equal(0xB3 - 50, character.Identity.Npc);
        Assert.Equal(1_000, character.Progression.ExperienceAward);
        Assert.Equal(1, character.Runtime.Hostile);
        Assert.Equal(1, character.Runtime.QuickFight);
    }

    // eclmenu.pas:WriteGbvmString (797-798) and types.pas:278 (String[15]).
    [Fact]
    public void AStringWrittenAtTheZoneOneBaseRenamesTheCurrentCharacter()
    {
        var character = CreateCharacter(1);
        var memory = new GbvmMemory { CharacterWindow = new EclCurrentCharacterWindow(new([character])) };

        memory.WriteString(GbvmMemory.Zone1Base, "Sir Karl of Vingaard");

        Assert.Equal("Sir Karl of Vin", character.Identity.Name);
    }

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Member {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
}
