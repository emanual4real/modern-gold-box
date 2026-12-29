using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;

namespace PoolOfRadiance.Formats.Tests;

public sealed class PoolMonsterRecordTests
{
    // POOLVARS.PAS, TCharacter: the offsets of the fields a party member uses, and OVL17.PAS:450-466 for the 9-byte
    // effects.
    [Fact]
    public void AMonsterReadsAsACharacter()
    {
        var record = new byte[PoolMonsterRecord.Length];
        record[0] = 3;
        "BOB"u8.CopyTo(record.AsSpan(1));
        record[0x10] = 17;
        record[0x2E] = (byte)Race.Human;
        record[0x30] = 30;
        record[0x32] = 33;
        record[0x33 + 10] = 1;
        record[0x84] = 0xFF;
        record[0x88 + 6] = 200;
        record[0x96 + (int)CharacterClass.Fighter] = 4;
        record[0xAC] = 0x10;
        record[0xAD] = 0x27;
        record[0x11B] = 30;

        var monster = PoolMonsterRecord.Read(record, [], [0x5A, 2, 1, 7, 1, 0, 0, 0, 0], new BaseItemTable([]));

        Assert.Equal(("BOB", 17, 30, 33, 30), (monster.Name, monster.Abilities[0], monster.Age,
            monster.MaximumHitPoints, monster.CurrentHitPoints));
        Assert.True(monster.KnownSpells[11]);
        Assert.True(monster.IsNonPlayer);
        Assert.Equal(200, monster.Coins[(int)CoinKind.Gold]);
        Assert.Equal(4, monster.Level(CharacterClass.Fighter));
        Assert.Equal(10_000, monster.Experience);
        var effect = Assert.Single(monster.Effects);
        // The record's $5A is kept under its shared number.
        Assert.Equal(((int)EffectKind.PoisonSaveBonus, 0x102, 7, 1), ((int)effect.Id, (int)effect.Duration, (int)effect.Strength, (int)effect.OnRemove));
    }

    // POOLVARS.PAS, TCharacter: the offsets a fight reads. A monster's race is 0, which no party member has.
    [Fact]
    public void AMonsterReadsItsFightValues()
    {
        var record = new byte[PoolMonsterRecord.Length];
        record[0x9F] = 4;
        byte[] attacks = [4, 2, 2, 1, 8, 6, 0xFF, 3];
        attacks.CopyTo(record.AsSpan(0xA1));
        record[0xB8] = 0x2C;
        record[0xB9] = 1;
        record[0xBA] = 5;
        record[0xC0] = 2;
        record[0x10E] = 1;

        var monster = PoolMonsterRecord.Read(record, [], [], new BaseItemTable([]));

        Assert.Equal((4, 2, 2, 1), ((int)monster.Attacks, (int)monster.SecondaryAttacks, (int)monster.BaseDamageRolls,
            (int)monster.SecondaryDamageRolls));
        Assert.Equal((8, 6, -1, 3), ((int)monster.BaseDamageSides, (int)monster.SecondaryDamageSides,
            (int)monster.BaseDamageModifier, (int)monster.SecondaryDamageModifier));
        Assert.Equal((Race.Monster, 4, 300, 5, 2, 1, false), (monster.Race, (int)monster.CreatureType,
            (int)monster.ExperienceValue, (int)monster.ExperiencePerHitPoint, (int)monster.IconSize, (int)monster.Side,
            monster.UsesStrength));
        // OVL17.PAS:488-530: a creature of the monsters' race can join, and is then saved with the party.
        Assert.True(PoolCompanions.CanJoin(monster));
        monster.Name = "ACOLYTE";
        monster.Npc = PartyAdditionRules.NonPlayer;
        Assert.Equal(Race.Monster, PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(monster)).Race);
    }

    [Fact]
    public void ARecordOfAnotherSizeIsRefused() =>
        Assert.Throws<InvalidDataException>(() => PoolMonsterRecord.Read(new byte[10], [], [], new BaseItemTable([])));
}
