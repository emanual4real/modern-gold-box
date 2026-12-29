using ModernGoldBox.Core.Treasure;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// The treasure a script lays before the party with no fight (OVL05.PAS:662-705, EndBattle): the companions' shares,
/// the experience and the treasure menu, on the shared <see cref="TreasureScreen"/>.
/// </summary>
public sealed partial class PoolOfRadianceFrontEnd
{
    private const string ContinuePrompt = "press <enter>/<return> to continue";
    private const string TreasureFound = "The party has found Treasure!";

    // The windows shown before the menu, each waiting for Enter.
    private readonly Queue<Action<IndexedCanvas>> notices = new();
    private TreasureScreen? loot;

    /// <summary>
    /// The party has found treasure, or won or fled a fight (OVL05.PAS:315-353, ShowBattleResult): the experience, then
    /// the treasure menu. A fight's experience has already been given.
    /// </summary>
    public void FindTreasure(IndexedCanvas canvas, IPoolCampView view, PoolBattleResult? battle = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(view);
        campView = view;
        current = Math.Clamp(current, 0, party.Count - 1);
        // The experience counts the whole treasure, before any share is hidden.
        var experience = battle?.Experience ?? PoolTreasureRewards.Experience(treasure, party.Count);
        if (battle is null)
        {
            foreach (var member in party)
            {
                PoolTreasureRewards.Award(member, experience);
            }
        }
        var headline = battle switch
        {
            { DuelWon: true } => "You have won the duel.",
            { DuelWon: false } => "You have lost the duel.",
            { Looted: true } => "The party has won.",
            { Fled: true } => "The party has fled.",
            _ => TreasureFound,
        };
        if (battle is { Looted: false, Fled: true })
        {
            experience = 0;
        }
        notices.Clear();
        var takers = PoolTreasureRewards.TakeShares(party, treasure);
        if (takers.Count > 0)
        {
            notices.Enqueue(target =>
            {
                for (var index = 0; index < takers.Count; index++)
                {
                    text.DisplayString(target, 5, 5 + (2 * index), 10, 0, $"{takers[index]} takes and hides his share.");
                }
            });
        }
        notices.Enqueue(target =>
        {
            text.DisplayString(target, 1, 3, 10, 0, headline);
            text.DisplayString(target, 1, 5, 10, 0, (battle?.DuelWon is null ? "Each character receives " : "The duelist receives ") + experience);
            text.DisplayString(target, 1, 7, 10, 0, "experience points.");
        });
        loot = new TreasureScreen(text, InterfaceState.Loot, new TakeHost(this, loot: true));
        ShowNotice(canvas);
        Pump(canvas);
    }

    private void ShowNotice(IndexedCanvas canvas)
    {
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        notices.Peek()(canvas);
        text.DisplayString(canvas, 0, 24, 15, 0, ContinuePrompt);
    }

    private void LootKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (notices.Count == 0)
        {
            loot!.PressKey(canvas, key, extended);
            return;
        }
        if (extended || key != '\r')
        {
            return;
        }
        notices.Dequeue();
        if (notices.Count > 0)
        {
            ShowNotice(canvas);
            return;
        }
        DrawTown(canvas);
        loot!.Open(canvas);
    }

    // OVL05.PAS:495-510: Detect Magic among the current member's memorized spells, whatever that member's state.
    private byte? TreasureDetect() => LootMenuRules.DetectSpell(
        party[current].MemorizedSpells.Select(slot => (slot.Spell, slot.Pending)), inPlay: true);

    // A notice waits for Enter, which the click is.
    private void LootClick(IndexedCanvas canvas, int column, int row)
    {
        if (notices.Count > 0)
        {
            LootKey(canvas, '\r', false);
            return;
        }
        loot!.PressClick(canvas, column, row);
    }

    // True while the treasure waits for input; false once it has been moved on.
    private bool PumpLoot(IndexedCanvas canvas)
    {
        if (view is not null || notices.Count > 0)
        {
            return true;
        }
        switch (loot!.Request)
        {
            case TreasureRequest.View:
                view = new CharacterViewScreen(text, new ViewHost(this));
                view.Open(canvas);
                return false;
            case TreasureRequest.Detect:
                // OVL05.PAS:495-525: the current member casts the Detect Magic the menu found.
                itemCast = new CastScreen(text, roster, new CampHost(this, InterfaceState.Loot));
                itemCast.OpenSpell(canvas, new Attempt(this, TreasureDetect()!.Value), fromItem: false);
                return false;
            case TreasureRequest.Redraw:
                DrawTown(canvas);
                loot.Continue(canvas);
                return false;
            case TreasureRequest.Closed:
                // What is left behind is lost (OVL05.PAS:682-689); pooled money stays.
                treasure.Items.Clear();
                loot = null;
                return false;
            default:
                return true;
        }
    }
}
