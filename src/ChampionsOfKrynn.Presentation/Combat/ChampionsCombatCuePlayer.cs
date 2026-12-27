using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>CoK's cue player: the shared one, with CoK's sounds and characters.</summary>
public sealed class ChampionsCombatCuePlayer(CanvasText text, PartyRosterPanel panel, ChampionsCombatView view)
    : CombatCuePlayer<CombatantState>(text, panel, view)
{
    protected override ushort EffectSound => KrynnSoundCommands.EffectMessage;

    protected override ushort DamageSound => KrynnSoundCommands.Damage;

    protected override IPartyMember Member(CombatantState creature) => new PartyMemberView(creature.Character);
}
