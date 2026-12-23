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
    public const string SaveWhichGame = "save which game: ";
    public const string LoadWhichGame = "load which game: ";
    public const string SlotMenu = "A B C D E F G H I J";

    private char? slotLetter;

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
        var existing = ExistingSlots?.Invoke() ?? [];
        if (!saving && existing.Count == 0)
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
            }
            menu.Menu.SelectedChoice = 1;
            menu.Open(canvas, saving ? SaveWhichGame : LoadWhichGame, SlotMenu);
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
            if (choiceAnswer <= 9)
            {
                slotLetter = (char)('A' + choiceAnswer);
                yield break;
            }
        }
    }
}
