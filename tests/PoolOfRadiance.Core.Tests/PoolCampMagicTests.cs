using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolCampMagicTests
{
    // Dice that always roll their highest.
    private sealed class HighDice : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    private static PoolCharacter Member(string name, byte spell = 0)
    {
        var member = new PoolCharacter
        {
            Name = name,
            Race = Race.Human,
            CombatSize = 1,
            CurrentHitPoints = 1,
            MaximumHitPoints = 20,
            Classes = ClassCombination.Cleric,
        };
        member.ClassLevels[(int)CharacterClass.Cleric] = 3;
        member.Abilities.AsSpan().Fill(10);
        if (spell != 0)
        {
            member.MemorizedSpells[0] = new(spell, false);
        }

        return member;
    }

    private static PoolCampMagic Camp(params PoolCharacter[] party) =>
        new(party, new([default!]), new HighDice());

    private static bool Has(PoolCharacter member, EffectKind effect) => member.Effects.Any(held => held.Id == (byte)effect);

    private sealed class Tens : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => 10;
    }

    // OVL24.PAS:434-448, SavingThrow raises the save hook outside a fight too; Shield, affect $11, adds 1.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEffectHelpsASaveOutsideAFight(bool helped)
    {
        var member = Member("Ann");
        member.SavingThrows[0] = 11;
        if (helped)
        {
            member.Effects.Add(new Effect(
                PoolOfRadiance.Core.Combat.PoolEffectTables.Id(0x11), 10, 0, 0));
        }

        var camp = new PoolCampMagic([member], new([default!]), new Tens());

        Assert.Equal(helped, camp.Saves(0, 0, 0));
    }

    // OVL24.PAS:389-402, the target hooks ($10) change the roll; invisibility, affect $19, takes 4.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEffectSpoilsAScriptsAttackRoll(bool invisible)
    {
        var member = Member("Ann");
        member.Combat.ArmorClass = 12;
        if (invisible)
        {
            member.Effects.Add(new Effect(PoolOfRadiance.Core.Combat.PoolEffectTables.Id(0x19), 10, 0, 0));
        }

        var camp = new PoolCampMagic([member], new([default!]), new Tens());

        Assert.Equal(!invisible, camp.Hits(0, 3));
    }

    // OVL22.PAS, spell 3: 1d8 to the chosen member, and the spell is spent (D1: it waits for the next rest).
    [Fact]
    public void CureLightWoundsHealsTheChosenMember()
    {
        PoolCharacter[] party = [Member("Ann", 3), Member("Ben")];

        Camp(party).Cast(0, 3, [1]);

        Assert.Equal((1, 9), (party[0].CurrentHitPoints, party[1].CurrentHitPoints));
        Assert.Equal(new StoredSpell(3, true), party[0].MemorizedSpells[0]);
    }

    // OVL22.PAS, spell 1: the whole party of the caster's side, with no enemy to be beside.
    [Fact]
    public void BlessTakesTheWholeParty()
    {
        PoolCharacter[] party = [Member("Ann", 1), Member("Ben")];

        var messages = Camp(party).Cast(0, 1, [0, 1]);

        Assert.All(party, member => Assert.True(Has(member, EffectKind.Bless)));
        Assert.Equal(["Ann is Blessed", "Ben is Blessed"], messages.Select(line => $"{line.Who.Name} {line.Text}"));
    }

    // The duration is 6 minutes for Bless (PoolSpellTable row 1), and time takes it off as RemoveAffect does.
    [Fact]
    public void AnEffectEndsWithItsTime()
    {
        PoolCharacter[] party = [Member("Ann", 1)];
        var camp = Camp(party);
        camp.Cast(0, 1, [0]);

        camp.PassMinutes(5);
        Assert.True(Has(party[0], EffectKind.Bless));

        camp.PassMinutes(5);
        Assert.False(Has(party[0], EffectKind.Bless));
    }

    [Fact]
    public void LosingACombatOnlySpellSpendsIt()
    {
        PoolCharacter[] party = [Member("Ann", 4)];

        Camp(party).Lose(0, 4);

        Assert.Equal(new StoredSpell(4, true), party[0].MemorizedSpells[0]);
    }
}
