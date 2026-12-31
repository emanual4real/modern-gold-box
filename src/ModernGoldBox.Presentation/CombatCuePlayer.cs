using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>
/// Shows the messages and flashes the effects of a turn made (charhlp.pas:PrintCreatureMessage 1009-1027 and PrintNameStringAnim 1266-1305, DKK):
/// the creature's name and its message in the panel on the right, an icon flashing over the creature as it shows, and the text delay after it.
/// It never blocks: <see cref="Advance"/> is the clock.
/// </summary>
public abstract class CombatCuePlayer<TCreature>(CanvasText text, PartyRosterPanel panel, CombatView<TCreature> view)
    where TCreature : CombatCreature
{
    private const byte LightGreen = 10;
    private const int PanelColumn = 23;
    private const int FirstRow = 10;
    private const int LastColumn = 38;
    private const int LastRow = 21;
    private const int SpellRow = 23;
    private const int BottomRow = 24;
    private const double FlashFrameMilliseconds = 70;
    private const byte EffectCell = 22;
    private const byte DamageCell = 24;

    /// <summary>The sound of a spell effect's flash.</summary>
    protected abstract ushort EffectSound { get; }

    /// <summary>The sound of a damage flash.</summary>
    protected abstract ushort DamageSound { get; }

    /// <summary>The creature as the panel names it.</summary>
    protected abstract IPartyMember Member(TCreature creature);

    private enum Phase
    {
        Idle,
        Flash,
        Wait,
    }

    private readonly Queue<CombatCue<TCreature>> queue = new();
    private readonly MessageWindow window = new(text);
    private Phase phase;
    private CombatCue<TCreature>? current;
    private double elapsed;
    private double waitRemaining;
    private int drawnFrame;
    private bool messageUp;
    private bool spellLineUp;
    private bool moveLineUp;

    /// <summary>Draws a creature's statistics panel; the playback supplies it.</summary>
    public Action<IndexedCanvas, TCreature>? ShowPanel { get; set; }

    /// <summary>GDVars.textDelay: a pause is this times 100 milliseconds, and an effect flash goes round this many times more than once.</summary>
    public byte TextDelay { get; set; } = 4;

    /// <summary>True while a cue is being shown or waits to be.</summary>
    public bool Busy => queue.Count > 0 || phase != Phase.Idle;

    public void Queue(IEnumerable<CombatCue<TCreature>> cues)
    {
        foreach (var cue in cues)
        {
            if (cue.Down && cue.Creature is { } falling)
            {
                // The icon stays on its cell until its fall is shown (cbtmap.pas:CreatureDowned).
                view.Dying.Add(falling);
            }
            queue.Enqueue(cue);
        }
    }

    public void Advance(IndexedCanvas canvas, ICombatScene<TCreature> fight, double milliseconds)
    {
        var budget = milliseconds;
        while (true)
        {
            switch (phase)
            {
                case Phase.Idle:
                    if (!queue.TryDequeue(out var cue))
                    {
                        return;
                    }
                    Begin(canvas, fight, cue);
                    break;
                case Phase.Flash:
                    elapsed += budget;
                    budget = 0;
                    var total = FlashFrames(current!) * FlashFrameMilliseconds;
                    if (elapsed < total)
                    {
                        var frame = (int)(elapsed / FlashFrameMilliseconds);
                        if (frame != drawnFrame)
                        {
                            drawnFrame = frame;
                            if (current!.Down)
                            {
                                view.DrawDown(canvas, fight, current.Creature!, frame, current.DownSize);
                            }
                            else
                            {
                                view.DrawFlash(canvas, fight, current.Creature!, current.Effect ? EffectCell : DamageCell, frame);
                            }
                        }
                        return;
                    }
                    if (current!.Down && current.Creature is { } fallen)
                    {
                        // cbtmap.pas:583-587: the fall is shown; now the icon goes and the corpse comes.
                        view.Dying.Remove(fallen);
                    }
                    view.EndSound();
                    // charhlp.pas:1301-1304: the view is drawn plain again; a damage flash (no repeats) then waits the text delay.
                    view.Draw(canvas, fight);
                    budget = elapsed - total;
                    if (current!.Effect || current.Down)
                    {
                        phase = Phase.Idle;
                    }
                    else
                    {
                        phase = Phase.Wait;
                        waitRemaining = TextDelay * 100;
                    }
                    break;
                default:
                    if (budget < waitRemaining)
                    {
                        waitRemaining -= budget;
                        return;
                    }
                    budget -= waitRemaining;
                    phase = Phase.Idle;
                    if (current is { BottomLine: true })
                    {
                        CanvasText.ClearRect(canvas, 0, BottomRow, 39, BottomRow);
                    }
                    // charhlp.pas:1023-1026: PrintCreatureMessage with a pause clears the window after it. An attack's own report
                    // only pauses (cbtacts.pas:364-376), so that what became of the defender is written under it.
                    if (current is { Creature: not null, Pause: true, ClearFirst: true })
                    {
                        ClearWindow(canvas);
                    }
                    break;
            }
        }
    }

    private void ClearWindow(IndexedCanvas canvas)
    {
        if (messageUp)
        {
            CanvasText.ClearRect(canvas, PanelColumn, FirstRow, LastColumn, LastRow);
            messageUp = false;
        }
        if (spellLineUp)
        {
            // magic.pas:1079-1081 (DKK): the "Spell:" line goes once the spell is done.
            CanvasText.ClearRect(canvas, 0, SpellRow, 39, SpellRow);
            spellLineUp = false;
        }
    }

    /// <summary>
    /// CoK combatai.pas:380-383 and PoR OVL09.PAS:400-401: 'Move/Attack, Move Left = n' stands on the bottom line while the
    /// computer's step is shown; null takes it away.
    /// </summary>
    public void ShowMoveLine(IndexedCanvas canvas, int? movesLeft)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (movesLeft is null && !moveLineUp)
        {
            return;
        }

        CanvasText.ClearRect(canvas, 0, BottomRow, 39, BottomRow);
        moveLineUp = movesLeft is not null;
        if (moveLineUp)
        {
            text.DisplayString(canvas, 0, BottomRow, LightGreen, 0, $"Move/Attack, Move Left = {movesLeft} ");
        }
    }

    // charhlp.pas:1283-1300: an effect flash goes round textDelay + 1 times, a damage flash once.
    private int FlashFrames(CombatCue<TCreature> cue) => cue.Down ? 9 : 4 * (cue.Effect ? TextDelay + 1 : 1);

    private void Begin(IndexedCanvas canvas, ICombatScene<TCreature> fight, CombatCue<TCreature> cue)
    {
        current = cue;
        if (cue.Focus is not null)
        {
            view.Focus(canvas, fight, cue);
            return;
        }
        if (cue.Clear)
        {
            ClearWindow(canvas);
            // cbtacts.pas:956-957: the attacker takes its first pose again.
            if (view is { Posed.Count: > 0 })
            {
                view.Posed = [];
                view.Draw(canvas, fight);
            }
            return;
        }
        if (cue.Panel && cue.Creature is { } shown)
        {
            ShowPanel?.Invoke(canvas, shown);
            messageUp = false;
            return;
        }
        if (cue.Sound != 0)
        {
            view.Sound?.Invoke(cue.Sound);
        }
        if (cue.Down && cue.Creature is not null)
        {
            // cbtmap.pas:551-561: the falling picture, nine frames.
            phase = Phase.Flash;
            elapsed = 0;
            drawnFrame = 0;
            view.DrawDown(canvas, fight, cue.Creature, 0, cue.DownSize);
            return;
        }
        if (cue.Creature is null && cue.Text.Length == 0 && !cue.Pause)
        {
            // A sound alone.
            return;
        }
        if (cue.BottomLine)
        {
            CanvasText.ClearRect(canvas, 0, BottomRow, 39, BottomRow);
            text.DisplayString(canvas, 0, BottomRow, LightGreen, 0, cue.Text);
        }
        else if (cue.Plain)
        {
            // TextRend.DisplayString(23, row, ...): a line on the panel with no name above it.
            text.DisplayString(canvas, PanelColumn, cue.Row, LightGreen, 0, cue.Text);
            messageUp = true;
        }
        else if (cue.Creature is { } creature)
        {
            // charhlp.pas:1009-1027: the name on the first row, the message under it.
            if (cue.ClearFirst)
            {
                CanvasText.ClearRect(canvas, PanelColumn, cue.Row, LastColumn, LastRow);
            }
            panel.DisplayCreatureName(canvas, Member(creature), PanelColumn, cue.Row, false, InterfaceState.InCombat);
            window.Print(canvas, PanelColumn, cue.Row + 1, LastColumn, cue.LastRow, LightGreen, 0, true, cue.Text);
            messageUp = true;
        }
        else if (cue.Text.Length > 0)
        {
            // magic.pas:PrintCastSpellMsg (DKK 2813-2815): "Spell:" and the name on row 23, light green.
            CanvasText.ClearRect(canvas, 0, SpellRow, 39, SpellRow);
            text.DisplayString(canvas, 0, SpellRow, LightGreen, 0, cue.Text);
            spellLineUp = true;
        }
        if (cue.Flash && cue.Creature is not null)
        {
            // charhlp.pas:1283-1286: the effect sound for an effect, the damage sound for damage.
            view.Sound?.Invoke(cue.Effect ? EffectSound : DamageSound);
            phase = Phase.Flash;
            elapsed = 0;
            drawnFrame = 0;
            view.DrawFlash(canvas, fight, cue.Creature, cue.Effect ? EffectCell : DamageCell, 0);
        }
        else if (cue.Pause)
        {
            phase = Phase.Wait;
            waitRemaining = TextDelay * 100;
        }
    }
}
