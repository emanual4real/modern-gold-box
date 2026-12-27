using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>DKK's cue player: the shared one, with DKK's sounds and characters.</summary>
public sealed class CombatCuePlayer(CanvasText text, PartyPanel panel, CombatView view) : CombatCuePlayer<RoundCreature>(text, panel, view)
{
    protected override ushort EffectSound => SoundCommands.Effect;

    protected override ushort DamageSound => SoundCommands.Damage;

    protected override IPartyMember Member(RoundCreature creature) => creature.Character;
}
