using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// The messages fxengine.pas:974-1033 InflictNonWeaponDamage prints outside
/// combat for the one point of damage effects 15 and 44 deal with element
/// mask 0 (effhndlr.pas:879-888, effhndlr.pas:1257-1268).
/// </summary>
internal static class NoncombatDamageMessages
{
    // fxengine.pas:994 'takes 1 point of damage ', then fxengine.pas:1001-1002
    // 'from Magic', because (mask and $08) = mask when the mask is 0.
    public const string OnePointFromMagic =
        "takes 1 point of damage from Magic";

    /// <summary>
    /// Adds the damage line, and the going-down line when the damage took
    /// <paramref name="character"/> out of play. Nothing is added when no
    /// damage was dealt.
    /// </summary>
    public static void Add(
        List<CreatureMessage>? messages,
        Character character,
        int damage)
    {
        if (messages is null || damage <= 0)
        {
            return;
        }

        // fxengine.pas:990 prints only for a creature in play, before
        // fxengine.pas:1004 applies the damage.
        messages.Add(new(character.Identity.Id, OnePointFromMagic, InPlay: true));
        if (character.InPlay)
        {
            return;
        }

        // fxengine.pas:1013-1019: 'Goes Down', with ', and is Dying' when
        // dying, or 'is killed' when dead, stoned or gone. fxengine.pas:1020-1022
        // pauses after it outside combat.
        var text = character.Status switch
        {
            CreatureStatus.Dead or
                CreatureStatus.Stoned or
                CreatureStatus.Gone => "is killed",
            CreatureStatus.Dying => "Goes Down, and is Dying",
            _ => "Goes Down",
        };
        messages.Add(new(character.Identity.Id, text, InPlay: false));
    }
}
