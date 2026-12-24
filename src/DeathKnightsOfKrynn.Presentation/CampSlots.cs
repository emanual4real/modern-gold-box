using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>saveload.pas:SaveGame (836-870) and LoadGame (679-735): the slot menu "A B C D E F G H I J", asked for a letter.</summary>
// PORT DEFECT: saveload.pas:690-702 LoadGame first asks "load from where?" (Death Knights saves or Champions of Krynn saves); the port loads
// only its own slots, since Champions saves are not read (CLAUDE.md: old saves need not be compatible).
// PORT DEFECT: saveload.pas:871-902 check the free disk space and retry a file that will not open; the port writes through the host, which
// reports a failure on the console.
public sealed partial class CampMenu
{
    public const string SaveWhichGame = CampSlotMenu.SaveWhichGame;
    public const string LoadWhichGame = "load which game: ";
    public const string SavingMessage = "Saving...Please Wait";
    public const string SlotMenu = CampSlotMenu.Words;
    public const string LoadMenu = SlotMenu + " Quick";
    private const byte QuickOrdinal = 10;

    private char? slotLetter;
    private bool slotQuick;

    /// <summary>
    /// Whether the quick save exists. The load menu then offers "Quick" after the slot letters.
    /// </summary>
    // PORT DEFECT: user addition (2026-12-23), not in saveload.pas:716-735: the quick save (F5, F7) is a separate file outside the slots,
    // and the load menu lists it as "Quick" when it exists.
    public Func<bool>? QuickSaveExists { get; set; }

    /// <summary>The letters that have a saved game (saveload.pas:716-725): the load menu offers only these.</summary>
    public Func<IReadOnlyList<char>>? ExistingSlots { get; set; }

    /// <summary>
    /// The camp's Save (camp.pas:1327-1347): asks the slot; <paramref name="done"/> gets its letter, or null when the player left with
    /// Escape.
    /// </summary>
    public void BeginSlotSave(IndexedCanvas canvas, Action<char?> done)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(done);
        flowEnd = _ => done(slotLetter);
        StartFlow(canvas, SlotFlow(canvas, saving: true));
    }

    // saveload.pas:855-860 and 722-735: with the words A to J, all offered to save, only the used slots to load; Escape leaves, and any
    // other extended key asks again.
    private IEnumerable<bool> SlotFlow(IndexedCanvas canvas, bool saving)
    {
        slotLetter = null;
        slotQuick = false;
        var existing = ExistingSlots?.Invoke() ?? [];
        var quick = !saving && QuickSaveExists?.Invoke() == true;
        if (!saving && existing.Count == 0 && !quick)
        {
            // saveload.pas:727: nothing saved, so the menu is not shown.
            yield break;
        }
        while (true)
        {
            if (!saving)
            {
                DkkFrames.ClearBox(canvas, 1, 1, 38, 22);
            }
            Array.Fill(menu.Menu.Ordinals, (byte)255);
            Array.Fill(menu.Menu.Keys, (char)255);
            if (saving)
            {
                menu.Menu.EnableChoices(9);
            }
            else
            {
                for (var index = 0; index < existing.Count; index++)
                {
                    menu.Menu.Ordinals[index] = (byte)(existing[index] - 'A');
                }
                if (quick)
                {
                    menu.Menu.Ordinals[existing.Count] = QuickOrdinal;
                }
            }
            menu.Menu.SelectedChoice = 1;
            menu.Open(canvas, saving ? SaveWhichGame : LoadWhichGame, saving ? SlotMenu : LoadMenu);
            mode = Mode.Choice;
            yield return true;
            if (choiceExtended)
            {
                if (choiceAnswer == Escape)
                {
                    yield break;
                }
                continue;
            }
            if (choiceAnswer == QuickOrdinal && quick)
            {
                slotQuick = true;
                yield break;
            }
            if (choiceAnswer <= 9)
            {
                slotLetter = (char)('A' + choiceAnswer);
                if (saving)
                {
                    // saveload.pas:914-918: the bottom line says "Saving...Please Wait" in light green while the game is written.
                    BeginBottomLine(canvas, SavingMessage);
                    yield return true;
                }
                yield break;
            }
        }
    }
}
