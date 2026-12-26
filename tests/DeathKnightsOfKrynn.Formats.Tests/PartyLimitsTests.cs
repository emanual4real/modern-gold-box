using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Import;
using DeathKnightsOfKrynn.Core.Characters;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from chargen.pas (DKK) AddCharacterMenu 1206-1270.
public sealed class PartyLimitsTests
{
    private static DeathKnightsCharacter Who(string name, byte npc = 0, bool ranger = false, byte id = 0)
    {
        var c = ResistanceEffectTests.Creature(0, 5).Character;
        sbyte[] levels = [0, 0, 0, 0, (sbyte)(ranger ? 3 : 0), 0, 0, 0];
        if (!ranger)
        {
            levels[2] = 3;
        }

        return c.With(_w => {
            _w.Identity = c.Identity.With(_w => { _w.Name = name; _w.Npc = npc; _w.CreatureId = id; });
            _w.Progression = c.Progression.With(_w => { _w.ClassLevels = levels; });
         });
    }

    [Fact]
    public void TheFirstCharacterAlwaysJoins() =>
        Assert.Equal(PartyAdditionFailure.None, PartyLimits.CanAdd([], Who("A", ranger: true)));

    [Fact]
    public void ASecondCopyIsRefused() =>
        Assert.Equal(PartyAdditionFailure.Duplicate, PartyLimits.CanAdd([Who("A")], Who("A")));

    [Fact]
    public void ASameNameWithAnotherIdentityIsAnotherCharacter() =>
        Assert.Equal(PartyAdditionFailure.None, PartyLimits.CanAdd([Who("A", id: 1)], Who("A", id: 2)));

    [Fact]
    public void SixPlayersAtMost()
    {
        var (party, refused) = PartyLimits.Fill(Enumerable.Range(1, 7).Select(i => Who($"P{i}")));
        Assert.Equal(6, party.Count);
        Assert.Equal(PartyAdditionFailure.PlayerLimit, Assert.Single(refused).Reason);
    }

    [Fact]
    public void NpcsFillTheRestUpToEight()
    {
        var npcs = Enumerable.Range(1, 5).Select(i => Who($"N{i}", npc: 0x81));
        var (party, refused) = PartyLimits.Fill(Enumerable.Range(1, 6).Select(i => Who($"P{i}")).Concat(npcs));
        Assert.Equal(8, party.Count);
        Assert.Equal(3, refused.Count);
        Assert.All(refused, r => Assert.Equal(PartyAdditionFailure.PartyLimit, r.Reason));
    }

    [Fact]
    public void APlayerCanBeTheNinthMember()
    {
        // five players and three NPCs make eight; the member count is not checked for a player (chargen.pas:1259-1263)
        var party = Enumerable.Range(1, 5).Select(i => Who($"P{i}")).Concat(Enumerable.Range(1, 3).Select(i => Who($"N{i}", npc: 0x81))).ToList();
        Assert.Equal(PartyAdditionFailure.None, PartyLimits.CanAdd(party, Who("P6")));
    }

    [Fact]
    public void ImportingKeepsAPaladinAndAnEvilCharacterInEitherOrder()
    {
        // User decision 2026-12-26: the Paladin refusals apply to the Add Character menu, not to importing a party.
        var paladin = Who("P");
        paladin.Progression.ClassLevels = [0, 0, 0, 3, 0, 0, 0, 0];
        var evil = Who("E");
        evil.Identity.Alignment = 2;

        Assert.Empty(PartyLimits.Fill([paladin, evil]).Refused);
        Assert.Empty(PartyLimits.Fill([evil, paladin]).Refused);
        Assert.Equal(PartyAdditionFailure.EvilWithPaladin, PartyLimits.CanAdd([paladin], evil));
        Assert.Equal(PartyAdditionFailure.PaladinWithEvil, PartyLimits.CanAdd([evil], paladin));
    }

    [Fact]
    public void ThreeRangersAtMost()
    {
        var (party, refused) = PartyLimits.Fill(Enumerable.Range(1, 4).Select(i => Who($"R{i}", ranger: true)));
        Assert.Equal(3, party.Count);
        Assert.Equal(PartyAdditionFailure.RangerLimit, Assert.Single(refused).Reason);
    }
}

public sealed class PartyLoaderLimitsTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "dkk-limits-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AFolderOfEightPlayersLoadsSixAndReportsTwo()
    {
        var codec = new DeathKnightsOfKrynn.Formats.Characters.DeathKnightsCharacterFileCodec();
        Directory.CreateDirectory(directory);
        for (var i = 1; i <= 8; i++)
        {
            var c = ResistanceEffectTests.Creature(0, 5).Character;
            c = c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Name = $"Hero{i}"; _w.Npc = 0; }); });
            File.WriteAllBytes(Path.Combine(directory, $"h{i}.json"), codec.Write(c));
        }

        var party = new DeathKnightsOfKrynn.Formats.Import.PartyFileLoader([new ChampionsPartyImporter()]).Load(directory);
        Assert.Equal(6, party.Members.Count);
        Assert.Equal(["Hero7", "Hero8"], party.Refused.Select(r => r.Name));
        Assert.All(party.Refused, r => Assert.Equal(PartyAdditionFailure.PlayerLimit, r.Reason));
    }
}
