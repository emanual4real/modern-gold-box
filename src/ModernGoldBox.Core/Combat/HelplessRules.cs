using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat;

/// <summary>charhlp.pas IsHelpless (CoK 643-652, DKK 683-691): the effects that leave a creature helpless.</summary>
// DECIDED (user, 2026-12-24, CH-11): effect 51 (Snake Charmed) counts in both games; DKK's list (gdconsts.pas:1550) leaves it out.
public static class HelplessRules
{
    public static bool IsHelplessEffect(EffectKind effect) =>
        effect is EffectKind.Helpless or EffectKind.Effect51 or EffectKind.Held or EffectKind.Sleep;
}
