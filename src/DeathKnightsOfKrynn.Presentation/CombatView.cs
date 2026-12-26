using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>DKK's arena view: the shared one, with DKK's combat frame, tiles and icons.</summary>
public sealed class CombatView(DkkGraphics graphics, DkkFrames frames) : CombatView<RoundCreature>(graphics)
{
    protected override byte OutsideTerrain => 21;

    protected override ushort StepSound => SoundCommands.Step;

    // cbtmap.pas:193-216: the clouds and the bodies, terrains 28 to 31.
    protected override bool HasOverlay(byte terrain) => terrain is >= 28 and <= 31;

    /// <summary>charhlp.pas:DisplayCombatInterface (1576-1581) after combatst.pas:LoadCombatTileSet: the frame, the tiles and the icons.</summary>
    public void Open(IndexedCanvas canvas, FightSession fight, bool dungeon, IReadOnlyList<int> moonPhases) =>
        Open(
            canvas,
            fight,
            graphics.LoadCombatTiles(dungeon),
            slot => LoadIcon(fight.Creatures[slot], fight.State.Combatants[slot].IsPartyMember, fight.MonsterIcons),
            () => frames.DrawCombatFrame(canvas, moonPhases));

    private IconImage[] LoadIcon(RoundCreature creature, bool partyMember, IReadOnlyDictionary<int, byte> monsterIcons)
    {
        try
        {
            var character = creature.Character;
            // saveload.pas:811-816: a party member whose NPC value is a non-player (bit 7) has the CPIC icon of its creature, not a
            // character's head and body.
            return partyMember && character.Identity.Npc < 0x80
                ? graphics.LoadCharIcon(character.Appearance.IconHead, character.Appearance.IconBody, character.Appearance.IconSize, character.Appearance.IconColors)
                : graphics.LoadMonsterIcon(monsterIcons.TryGetValue(character.Appearance.PartyOrder, out var picture) && !partyMember
                    ? picture
                    : character.Identity.CreatureId);
        }
        catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or EndOfStreamException or IOException)
        {
            // A missing or damaged icon is left out; the creature is still in the fight.
            return [];
        }
    }
}
