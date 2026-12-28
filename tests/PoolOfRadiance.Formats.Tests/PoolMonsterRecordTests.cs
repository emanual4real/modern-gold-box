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
        Assert.Equal((0x5A, 0x102, 7, 1), (effect.Id, effect.Duration, effect.Strength, effect.OnRemove));
    }

    [Fact]
    public void ARecordOfAnotherSizeIsRefused() =>
        Assert.Throws<InvalidDataException>(() => PoolMonsterRecord.Read(new byte[10], [], [], new BaseItemTable([])));
}
