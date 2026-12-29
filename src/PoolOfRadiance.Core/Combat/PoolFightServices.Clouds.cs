using ModernGoldBox.Core.Combat;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The stinking clouds: what they do to those inside (OVL24.PAS:354-390) and when they clear.</summary>
internal sealed partial class PoolFightServices
{
    private const byte Coughing = 0x1E;
    private const byte Nauseous = 0x1F;

    // Those already coughing or helpless, the animated, and two kinds of immunity.
    private static readonly byte[] CloudProof = [Coughing, Nauseous, 0x20, 0x6F, 0x7D];

    private readonly List<(PoolCreature Owner, byte Data, SpellCloud<PoolCreature> Cloud)> clouds = [];

    // A save leaves a cough for a round; without one the creature is helpless for 1d4 + 1.
    private void ApplyCloud(PoolCreature creature)
    {
        if (!creature.InPlay || !movement.Probe(creature, 8).StinkingCloud ||
            CloudProof.Any(number => PoolEffectEngine.Affect(creature, number) is not null))
        {
            return;
        }

        var saved = RollSavingThrow(creature, 0, 0);
        var number = saved ? Coughing : Nauseous;
        var minutes = saved ? 1 : random.Next(1, 4) + 1;
        if (effects.ApplyAffect(
            creature, number, (ushort)minutes, 0xFF, false, false, saved,
            saved ? "starts to cough" : "chokes and gags from nausea"))
        {
            effects.CallHandler(PoolEffectTables.Id(number), creature, PoolEffectEngine.Affect(creature, number), false);
        }
    }

    // OVL22.PAS, CastStinkingCloud: the effect on the caster names the cloud by their count of earlier ones.
    // SOURCE DEFECT: the count leaves out the newest cloud on the list, so two clouds can share a name.
    byte IPoolSpellHost.TrackCloud(PoolCreature owner, SpellCloud<PoolCreature> cloud, byte level)
    {
        var count = clouds.SkipLast(1).Count(made => made.Owner == owner);
        var data = unchecked((byte)(level + count * 16));
        clouds.Add((owner, data, cloud));
        return data;
    }

    // OVL12.PAS:911, ClearCloud.
    void IPoolEffectHost.ClearCloud(PoolCreature owner, byte data)
    {
        var at = clouds.FindIndex(made => made.Owner == owner && made.Data == data);
        if (at < 0)
        {
            return;
        }

        clouds[at].Cloud.Countdown = CombatCloud.Dispelled;
        clouds.RemoveAt(at);
        if (AreaEffects.CountDownAreaEffects(fight, true))
        {
            Cues.BottomLine(RoundTexts.AirClears);
        }
    }
}
