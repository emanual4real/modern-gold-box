using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Formats.Tests;

// OVL03.PAS:1768-1860, DamagePartyCommand, and RES12.PAS:1374-1420, ApplyDamage.
public sealed class PoolScriptDamageTests
{
    private sealed class High : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    private sealed class Party(params PoolCharacter[] members) : IPoolScriptParty
    {
        public IReadOnlyList<PoolCharacter> Members { get; } = members;

        public int Selected { get; set; }

        public void RemoveSelected()
        {
        }

        public IReadOnlyList<long> PassMinutes(int minutes) => [0, 0, 0, 0, 0, 0, 0];

        public void ItemsChanged(PoolCharacter member)
        {
        }

        public void Join(PoolCharacter member)
        {
        }
    }

    private static PoolScriptMachine Machine(IPoolScriptParty party, params byte[] code)
    {
        var start = 0x9914;
        byte[] entry = [0, 2, (byte)start, (byte)(start >> 8)];
        var machine = new PoolScriptMachine(new High());
        machine.Memory.Party = party;
        machine.Load([0, 0, .. entry, .. entry, .. entry, .. entry, .. entry, .. code]);
        return machine;
    }

    // The whole party, no save, one die of six and 4: ten points each.
    private static readonly byte[] TenEach = [46, 0, 0xE0, 0, 1, 0, 6, 0, 4, 0, 0, 0x00];

    [Fact]
    public void DamageKnocksMembersOutAndTheScriptGoesOn()
    {
        var one = new PoolCharacter { Name = "ONE", CurrentHitPoints = 12, MaximumHitPoints = 12 };
        var two = new PoolCharacter { Name = "TWO", CurrentHitPoints = 7, MaximumHitPoints = 7 };

        var events = Machine(new Party(one, two), TenEach).Run(PoolScriptEntry.Step).ToList();

        Assert.Equal(
            ["  ONE is hit FOR 10 points of Damage.", "  TWO is hit FOR 10 points of Damage."],
            events.OfType<TextEvent>().Select(line => line.Text));
        Assert.Equal((2, CreatureStatus.Okay), ((int)one.CurrentHitPoints, one.Status));
        Assert.Equal((0, CreatureStatus.Dying), ((int)two.CurrentHitPoints, two.Status));
        Assert.IsType<ContinueEvent>(events[^1]);
    }

    [Fact]
    public void APartyWithNobodyUpIsDestroyedAndNoScriptRunsOn()
    {
        var one = new PoolCharacter { Name = "ONE", CurrentHitPoints = 3, MaximumHitPoints = 3 };
        var machine = Machine(new Party(one), TenEach);

        var events = machine.Run(PoolScriptEntry.Step).ToList();

        Assert.IsType<PartyDestroyedEvent>(events[^1]);
        Assert.True(machine.PartyDestroyed);
        Assert.Empty(machine.Run(PoolScriptEntry.Search));
    }

    [Fact]
    public void TheStatusIsSavedWithTheCharacter()
    {
        var one = new PoolCharacter { Name = "ONE", Race = Race.Elf, Status = CreatureStatus.Unconscious };

        var loaded = PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(one));

        Assert.Equal(CreatureStatus.Unconscious, loaded.Status);
    }

    // OVL24.PAS:739-757, HealCharacter: an unconscious member gets up out of a fight; a dead one gets nothing.
    [Theory]
    [InlineData(CreatureStatus.Unconscious, true, CreatureStatus.Okay)]
    [InlineData(CreatureStatus.Dying, true, CreatureStatus.Okay)]
    [InlineData(CreatureStatus.Dead, false, CreatureStatus.Dead)]
    public void HealingGetsADownedMemberUp(CreatureStatus status, bool healed, CreatureStatus after)
    {
        var one = new PoolCharacter { Name = "ONE", MaximumHitPoints = 5, Status = status };

        Assert.Equal(healed, PoolDamageRules.Heal(one, 1));
        Assert.Equal(after, one.Status);
    }
}
