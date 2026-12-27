using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>saveload.pas:SaveGame (836-967): the slot and quit questions are the shared camp screens'.</summary>
// PORT DEFECT: saveload.pas:690-702 LoadGame first asks "load from where?" (Death Knights saves or Champions of Krynn saves); the port loads
// only its own slots, since Champions saves are not read (CLAUDE.md: old saves need not be compatible).
// PORT DEFECT: saveload.pas:871-902 check the free disk space and retry a file that will not open; the port writes through the host, which
// reports a failure on the console.
public sealed partial class CampMenu
{
    public const string SaveWhichGame = CampSlotMenu.SaveWhichGame;
    public const string SavingMessage = "Saving...Please Wait";
    public const string SlotMenu = CampSlotMenu.Words;

    private Action<char>? saveChosen;

    /// <summary>
    /// Whether the quick save exists. The load menu then offers "Quick" after the slot letters.
    /// </summary>
    // PORT DEFECT: user addition (2026-12-23), not in saveload.pas:716-735: the quick save (F5, F7) is a separate file outside the slots,
    // and the load menu lists it as "Quick" when it exists.
    public Func<bool>? QuickSaveExists { get; set; }

    /// <summary>The letters that have a saved game (saveload.pas:716-725): the load menu offers only these.</summary>
    public Func<IReadOnlyList<char>>? ExistingSlots { get; set; }

    /// <summary>
    /// The camp's Save (camp.pas:1327-1347): asks the slot; <paramref name="save"/> gets its letter. "Quit to DOS" follows,
    /// after a save and after Escape.
    /// </summary>
    public void BeginSlotSave(IndexedCanvas canvas, Action<char> save)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(save);
        saveChosen = save;
        mode = Mode.Camp;
        Screens.OpenSaveSlots(canvas);
    }

    // saveload.pas:914-918: the bottom line says "Saving...Please Wait" in light green while the game is written.
    private void SaveChosenSlot(IndexedCanvas canvas)
    {
        var letter = Screens.SaveSlot;
        flowEnd = c =>
        {
            saveChosen?.Invoke(letter);
            mode = Mode.Camp;
            Screens.OpenQuit(c);
        };
        StartFlow(canvas, SavingFlow(canvas));
    }

    private IEnumerable<bool> SavingFlow(IndexedCanvas canvas)
    {
        BeginBottomLine(canvas, SavingMessage);
        yield return true;
    }
}
