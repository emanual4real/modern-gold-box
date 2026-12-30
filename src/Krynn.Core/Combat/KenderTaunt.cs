using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>The Kender's yell (fxengine.pas:YellTaunt; CoK and DKK 192-206 alike).</summary>
public static class KenderTaunt
{
    private const byte WantsToKill = (byte)EffectKind.Effect91;

    /// <summary>
    /// The yeller becomes the yell target, and every okay creature of Intelligence above 3 on another side that is not helpless and
    /// fails a type 4 saving throw "wants to kill" it (effect 91, no end, strength 255).
    /// </summary>
    // The message is a TString40 (fxengine.pas:152): 'wants to kill ' plus the name, cut at 40 characters.
    public static void Yell<T>(
        GoldBoxEffectEngine<T> engine, IEnumerable<T> creatures, T yeller, string name, Func<T, int> intelligence, Func<T, bool> isHelpless)
        where T : CombatCreature, IKrynnEffectSubject
    {
        engine.State.YellTarget = yeller;
        var text = "wants to kill " + name;
        if (text.Length > 40)
        {
            text = text[..40];
        }

        foreach (var candidate in creatures.ToList())
        {
            if (candidate.Character.Status == CreatureStatus.Okay
                && intelligence(candidate) > 3
                && candidate.Side != yeller.Side
                && !isHelpless(candidate)
                && !engine.Host.RollSavingThrow(candidate, 4, 0))
            {
                engine.AddEffectWithMessage(candidate, WantsToKill, 0, 255, false, false, false, text);
            }
        }
    }
}
