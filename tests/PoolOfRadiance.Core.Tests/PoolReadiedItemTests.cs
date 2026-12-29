using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Tests;

/// <summary>OVL12.PAS:2241-2380, the handlers ReadyItem runs for an item whose third byte is above $7F.</summary>
public sealed class PoolReadiedItemTests
{
    private sealed class HighDice : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    private static Item Worn(byte special, byte effect = 0) =>
        new("item", 0, [0, 0, 0], 0, 0, true, 0, false, 1, 0, 0, 0, effect, special, null);

    private static (PoolCharacter Member, PoolCampMagic Camp) Wearer(byte strength = 12)
    {
        var member = new PoolCharacter { Name = "Ann", CurrentHitPoints = 30, MaximumHitPoints = 30 };
        member.Abilities.AsSpan().Fill(10);
        member.Abilities[(int)Ability.Strength] = strength;
        return (member, new([member], new([default!]), new HighDice()));
    }

    private static int Count(PoolCharacter member, byte affect) =>
        member.Effects.Count(effect => effect.Id == (byte)PoolMagicIds.ToEffectKind(affect));

    private static void Ready(PoolCharacter member, PoolCampMagic camp, Item item, bool putAway = false)
    {
        item.Equipped = !putAway;
        camp.ItemReadied(0, item, putAway);
    }

    // ApplyItemSecondAffect: the affect the second byte names lasts while the item is readied.
    [Fact]
    public void AnItemsAffectLastsWhileItIsReadied()
    {
        var (member, camp) = Wearer();
        var ring = Worn(0x80, effect: 0x3D);

        Ready(member, camp, ring);
        Assert.Equal(1, Count(member, 0x3D));
        Ready(member, camp, ring, putAway: true);
        Assert.Equal(0, Count(member, 0x3D));
    }

    // GiveExceptionalStrength: 18/100 while worn, and the old strength back.
    [Fact]
    public void GauntletsGiveExceptionalStrength()
    {
        var (member, camp) = Wearer();
        var gauntlets = Worn(0x83);

        Ready(member, camp, gauntlets);
        Assert.Equal((18, 100), (member.Score(Ability.Strength), member.ExceptionalStrength));
        Ready(member, camp, gauntlets, putAway: true);
        Assert.Equal((12, 0), (member.Score(Ability.Strength), member.ExceptionalStrength));
    }

    [Theory]
    [InlineData(18, false)]
    [InlineData(19, true)]
    public void AGiantsWeaponNeedsAGiantsStrength(byte strength, bool readied)
    {
        var (member, camp) = Wearer(strength);
        var club = Worn(0x87);

        Ready(member, camp, club);

        Assert.Equal(readied, club.Equipped);
    }

    // AlignmentBoundWeaponHurtsOthers: the low half of the second byte is the alignment, the high half the damage.
    [Fact]
    public void AnAlignmentBoundWeaponHurtsAnother()
    {
        var (member, camp) = Wearer();
        var sword = Worn(0x84, effect: (byte)(0x50 | ((int)member.Alignment + 1)));

        Ready(member, camp, sword);

        Assert.False(sword.Equipped);
        Assert.Equal(25, member.CurrentHitPoints);
    }

    // EndSpiritualHammerWhenHammerRemoved ($89): putting the hammer away ends the spell ($17).
    [Fact]
    public void PuttingTheHammerAwayEndsItsSpell()
    {
        var (member, camp) = Wearer();
        member.Effects.Add(new ModernGoldBox.Core.Characters.Effect(PoolOfRadiance.Core.Combat.PoolEffectTables.Id(0x17), 10, 0, 0));
        var hammer = Worn(0x89);

        Ready(member, camp, hammer);
        Assert.Equal(1, Count(member, 0x17));
        Ready(member, camp, hammer, putAway: true);
        Assert.Equal(0, Count(member, 0x17));
    }
}
