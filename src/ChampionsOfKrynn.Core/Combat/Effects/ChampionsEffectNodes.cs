using System.Runtime.CompilerServices;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>
/// The <see cref="Effect"/> nodes the shared engine works on for the <see cref="ActiveEffect"/> records a CoK character keeps. One
/// record always gives the same node and the other way round, because the engine tells nodes apart by reference.
/// </summary>
// Unimplemented: CoK's characters keep the shared Effect themselves (CLAUDE.md, "Characters and shared rules"); this goes when they do.
internal static class ChampionsEffectNodes
{
    private static readonly ConditionalWeakTable<ActiveEffect, Effect> Nodes = [];
    private static readonly ConditionalWeakTable<Effect, ActiveEffect> Records = [];

    public static IReadOnlyList<Effect> Of(Character character) => [.. character.Effects.Select(NodeOf)];

    public static void Set(Character character, IReadOnlyList<Effect> effects) =>
        character.ReplaceEffects([.. effects.Select(RecordOf)]);

    public static Effect NodeOf(ActiveEffect record)
    {
        if (!Nodes.TryGetValue(record, out var node))
        {
            node = new Effect((byte)record.Id.Kind, record.Duration, record.Strength, record.OnRemove);
            Pair(record, node);
        }

        return node;
    }

    public static ActiveEffect RecordOf(Effect node)
    {
        if (!Records.TryGetValue(node, out var record))
        {
            record = new ActiveEffect(new((ModernGoldBox.Core.Magic.EffectKind)node.Id), node.Duration, node.Strength, node.OnRemove);
            Pair(record, node);
        }

        return record;
    }

    private static void Pair(ActiveEffect record, Effect node)
    {
        Nodes.Add(record, node);
        Records.Add(node, record);
    }
}
