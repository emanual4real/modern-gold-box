using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>CoK's rows for the shared fight list: the caster's memorized spells, or a scroll's spells.</summary>
internal sealed class ChampionsFightSpellList(CanvasText text, BaseItemCatalog? baseItems, Action<IndexedCanvas> drawFrame)
{
    private readonly CombatSpellList list = new(text, drawFrame);

    public bool IsOpen => list.IsOpen;

    /// <summary>The list for one pick; <paramref name="chosen"/> is told the spell, or 0 when the list is left or empty.</summary>
    public IEnumerable<bool> Pick(IndexedCanvas canvas, CombatantState caster, Item? scroll, Action<byte> chosen)
    {
        var character = caster.Character;
        var mode = scroll is null ? SpellMenuMode.Memorized : SpellMenuMode.CurrentScroll;
        var rows = new SpellMenuListBuilder(baseItems: baseItems).Build(character, mode, inCombat: true, currentScroll: scroll).Rows
            ?? [];
        var lines = rows.Select(SpellMenuMembers.From).Select(member => new VerticalMenuRow(member.Text, member.IsLabel)).ToArray();
        return list.Pick(
            canvas, character.Identity.Name, (byte)CreatureNameColor.For(character),
            scroll is null ? CastScreen.MemoryTitle : CastScreen.ScrollTitle, lines,
            row => chosen(row is { } index && rows[index].Entry is { } entry ? (byte)entry.Spell.Kind : (byte)0));
    }

    public void PressKey(IndexedCanvas canvas, char key, bool extended) => list.PressKey(canvas, key, extended);

    public void PressClick(IndexedCanvas canvas, int column, int row) => list.PressClick(canvas, column, row);
}
