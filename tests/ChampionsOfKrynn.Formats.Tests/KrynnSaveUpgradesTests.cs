using System.Text.Json.Nodes;
using ChampionsOfKrynn.Formats.Saves;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// Version 1 saves wrote Champions of Krynn's spell and effect numbers;
/// version 2 writes names of the shared lists (docs/dev/krynn/dkk/unified-ids.md).
/// </summary>
public sealed class KrynnSaveUpgradesTests
{
    private const string Version1 = """
        {
          "party": { "members": [ {
            "identity": { "name": "Tanis" },
            "spells": {
              "memorized": [ { "slot": 0, "spell": 2, "pending": false } ],
              "known": [ 1, 2, 56 ]
            },
            "effects": [ { "id": 2, "duration": 5 }, { "id": 68, "duration": 1 } ],
            "items": [
              { "variant": { "standard": { "charges": 1, "effect": 2, "special": 0 }, "scroll": null } },
              { "variant": { "standard": null, "scroll": [ { "spell": 4, "pending": true } ] } }
            ]
          } ] }
        }
        """;

    [Fact]
    public void RenamesNumbersToTheNamesOfTheSharedLists()
    {
        var root = KrynnSaveUpgrades.Upgrade(1, JsonNode.Parse(Version1)!.AsObject());

        var member = root["party"]!["members"]![0]!;
        // Spell 2 and effect 2 are both "Curse" in CoK, but two different
        // entries of the shared lists; spell 56 is Restoration there.
        Assert.Equal("Curse", member["spells"]!["memorized"]![0]!["spell"]!.GetValue<string>());
        Assert.Equal(
            ["BlessCleric", "Curse", "Restoration"],
            member["spells"]!["known"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.Equal("Curse", member["effects"]![0]!["id"]!.GetValue<string>());
        Assert.Equal("ExplodeWhenDowned", member["effects"]![1]!["id"]!.GetValue<string>());
        Assert.Equal(
            "CauseLightWounds",
            member["items"]![1]!["variant"]!["scroll"]![0]!["spell"]!.GetValue<string>());
    }

    [Fact]
    public void LeavesAnItemEffectByteAsItIs()
    {
        var root = KrynnSaveUpgrades.Upgrade(1, JsonNode.Parse(Version1)!.AsObject());

        var standard = root["party"]!["members"]![0]!["items"]![0]!["variant"]!["standard"]!;
        Assert.Equal(2, standard["effect"]!.GetValue<int>());
    }

    [Fact]
    public void LeavesACurrentFileAlone()
    {
        var root = JsonNode.Parse(Version1)!.AsObject();

        var result = KrynnSaveUpgrades.Upgrade(KrynnSaveUpgrades.NamedMagicVersion, root);

        Assert.Equal(2, result["party"]!["members"]![0]!["spells"]!["memorized"]![0]!["spell"]!.GetValue<int>());
    }
}
