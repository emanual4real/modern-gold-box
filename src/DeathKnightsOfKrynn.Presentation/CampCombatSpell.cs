using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// cbtacts.pas:CastSpellCombat (1206-1207): the full-screen list "Spells in Memory" of viewchar.pas:SpellMenu(0, 1), which the camp's Cast
/// uses too, opened over a fight to pick the spell. The caller casts it.
/// </summary>
public sealed partial class CampMenu
{
    /// <summary>
    /// viewchar.pas:UseItem (DKK 769-775) in a fight: SpellMenu(2, 1), the full-screen list of the scroll's spells for the current member;
    /// <see cref="IsOpen"/> turns false when a spell is picked or the list is left.
    /// </summary>
    public void BeginCombatScroll(IndexedCanvas canvas, int itemIndex)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        IsOpen = true;
        CombatPickedSpell = 0;
        flowEnd = _ => IsOpen = false;
        StartFlow(canvas, CombatScrollFlow(canvas, itemIndex));
    }

    private IEnumerable<bool> CombatScrollFlow(IndexedCanvas canvas, int itemIndex)
    {
        currentScrollIndex = itemIndex;
        spellIndex = -1;
        if (BeginSpellMenu(canvas, SpellRules.ListMode.CurrentScroll, 1))
        {
            yield return true;
        }
        CombatPickedSpell = pickedSpell;
        currentScrollIndex = null;
        RedrawRequested = false;
    }

    /// <summary>The spell the combat list picked, or 0 when it was left or had nothing to list.</summary>
    public byte CombatPickedSpell { get; private set; }

    /// <summary>Opens the list for the current member; <see cref="IsOpen"/> turns false when a spell is picked or the list is left.</summary>
    public void BeginCombatSpell(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        IsOpen = true;
        CombatPickedSpell = 0;
        flowEnd = _ => IsOpen = false;
        StartFlow(canvas, CombatSpellFlow(canvas));
    }

    private IEnumerable<bool> CombatSpellFlow(IndexedCanvas canvas)
    {
        spellIndex = -1;
        if (BeginSpellMenu(canvas, SpellRules.ListMode.Memorized, 1))
        {
            yield return true;
        }
        CombatPickedSpell = pickedSpell;
        // The host draws the combat interface again, as cbtacts.pas:1214 does.
        RedrawRequested = false;
    }
}
