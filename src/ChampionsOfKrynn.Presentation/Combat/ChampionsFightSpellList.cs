using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// ViewChar.SpellMenu and magic.pas:SpellSelection in a fight: the full-screen list of the caster's memorized spells, or of a scroll's
/// spells, with 'Cast Exit' below it.
/// </summary>
internal sealed class ChampionsFightSpellList(CanvasText text, BaseItemCatalog? baseItems, Action<IndexedCanvas> drawFrame)
{
    private const byte LightGreen = 10;

    private VerticalMenuView? menu;
    private IReadOnlyList<SpellMenuRow> rows = [];
    private byte picked;

    public bool IsOpen => menu is { IsOpen: true };

    /// <summary>The list for one pick; <paramref name="chosen"/> is told the spell, or 0 when the list is left or empty.</summary>
    public IEnumerable<bool> Pick(IndexedCanvas canvas, CombatantState caster, Item? scroll, Action<byte> chosen)
    {
        picked = 0;
        if (Open(canvas, caster, scroll))
        {
            while (IsOpen)
            {
                yield return true;
            }
        }

        chosen(picked);
    }

    public void PressKey(IndexedCanvas canvas, char key, bool extended) => Answer(menu?.PressKey(canvas, key, extended));

    public void PressClick(IndexedCanvas canvas, int column, int row) =>
        Answer(menu?.PressClick(canvas, column, row, new MenuClickContext()));

    private bool Open(IndexedCanvas canvas, CombatantState caster, Item? scroll)
    {
        var character = caster.Character;
        var mode = scroll is null ? SpellMenuMode.Memorized : SpellMenuMode.CurrentScroll;
        rows = new SpellMenuListBuilder(baseItems: baseItems).Build(character, mode, inCombat: true, currentScroll: scroll).Rows ?? [];
        if (!rows.Any(row => !row.IsHeader))
        {
            return false;
        }

        drawFrame(canvas);
        var name = character.Identity.Name;
        var color = (byte)CreatureNameColor.For(character);
        text.DisplayString(canvas, 1, 1, color, 0, name + "'s");
        text.DisplayString(canvas, name.Length + 4, 1, LightGreen, 0, scroll is null ? "Spells in Memory" : "Spells on Scroll");

        var bottom = new HorizontalMenu();
        bottom.EnableChoices(0);
        bottom.SelectedChoice = 1;
        menu = new VerticalMenuView(text, new HorizontalMenuView(text, bottom), new MenuClickContext());
        var lines = rows.Select(SpellMenuMembers.From).Select(member => new VerticalMenuRow(member.Text, member.IsLabel)).ToArray();
        menu.Open(canvas, "Choose Spell: ", "Cast", lines, 1, 5, 38, 22, true, 0, 0, 0, true);
        return true;
    }

    private void Answer(VerticalMenuResult? result)
    {
        if (result is null)
        {
            return;
        }

        // Choice 0 is Cast; Exit and Escape give no row.
        picked = result is { Row: { } row, Key: 0 } && rows[row].Entry is { } entry ? (byte)entry.Spell.Kind : (byte)0;
        menu = null;
    }
}
