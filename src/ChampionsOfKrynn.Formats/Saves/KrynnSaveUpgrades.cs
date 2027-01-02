using System.Text.Json.Nodes;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;

namespace ChampionsOfKrynn.Formats.Saves;

/// <summary>
/// Brings older Champions of Krynn JSON saves up to the current version.
/// </summary>
/// <remarks>
/// Version 1 wrote spells and effects as Champions of Krynn's numbers; version
/// 2 writes the names of the shared lists (docs/dev/krynn/dkk/unified-ids.md).
/// The conversion works on the JSON, finds every character by its fields, and
/// changes nothing else.
/// </remarks>
public static class KrynnSaveUpgrades
{
    /// <summary>The version that first saved spells and effects by name.</summary>
    public const int NamedMagicVersion = 2;

    public static JsonObject Upgrade(int fromVersion, JsonObject root)
    {
        if (fromVersion < NamedMagicVersion)
        {
            Walk(root);
        }

        return root;
    }

    private static void Walk(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj.ContainsKey("identity") &&
                    obj.ContainsKey("spells") &&
                    obj.ContainsKey("effects"))
                {
                    UpgradeCharacter(obj);
                    return;
                }

                foreach (var (_, child) in obj.ToArray())
                {
                    Walk(child);
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    Walk(child);
                }

                break;
        }
    }

    private static void UpgradeCharacter(JsonObject character)
    {
        if (character["spells"] is JsonObject spells)
        {
            if (spells["memorized"] is JsonArray memorized)
            {
                foreach (var entry in memorized.OfType<JsonObject>())
                {
                    Rename(entry, "spell", SpellName);
                }
            }

            if (spells["known"] is JsonArray known)
            {
                for (var index = 0; index < known.Count; index++)
                {
                    if (known[index] is JsonValue value && value.TryGetValue<byte>(out var number))
                    {
                        known[index] = SpellName(number);
                    }
                }
            }
        }

        if (character["effects"] is JsonArray effects)
        {
            foreach (var entry in effects.OfType<JsonObject>())
            {
                Rename(entry, "id", number => KrynnMagicNames.Name(EffectId.FromChampions(number)));
            }
        }

        if (character["items"] is JsonArray items)
        {
            foreach (var item in items.OfType<JsonObject>())
            {
                if (item["variant"] is JsonObject { } variant &&
                    variant["scroll"] is JsonArray scroll)
                {
                    foreach (var entry in scroll.OfType<JsonObject>())
                    {
                        Rename(entry, "spell", SpellName);
                    }
                }
            }
        }
    }

    private static string SpellName(byte number) =>
        KrynnMagicNames.Name(SpellId.FromChampions(number));

    private static void Rename(JsonObject entry, string property, Func<byte, string> name)
    {
        if (entry[property] is JsonValue value && value.TryGetValue<byte>(out var number))
        {
            entry[property] = name(number);
        }
    }
}
