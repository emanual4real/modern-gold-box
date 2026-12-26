using Krynn.Core.Magic;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// camp.pas:NoncombatCastMenu (271-299), magic.pas:CastSpell's camp half (992-1010, 1018-1020, 1073-1085), NoncombatCastTargetMenu
/// (957-990) and charhlp.pas:SelectChar (1657-1720). The questions and the target choice wait on the player, so they are steps of a
/// flow; the rules run in <see cref="SpellCaster.CastSpell"/> with the answers already known.
/// </summary>
// PORT DEFECT: magic.pas:CastSpell runs the handler while it still has the camp's screens open and shows each message as it happens;
// here the handler's messages are collected and shown one after another when it has finished.
// Unimplemented: the spells' animations (the moving icon and sound).
public sealed partial class CampMenu
{
    public const string NoSpellsMessage = "has no spells memorized";
    public const string CastsText = "casts";
    public const string CantCastHere = "Can't be cast here...";
    public const string LoseQuery = "Lose it? ";
    public const string TargetPrompt = "cast spell on whom";

    public const string ThatItem = "That item";
    public const string CombatOnlyItem = "Is a combat-only item...";
    public const string UseItemQuery = "Use it? ";

    private bool castingFromItem;
    private bool castDone;
    private int noncombatTarget = -1;
    private int targetCursor;
    private PartyTargetAnswer targetOutcome;
    private readonly PartyTargetPrompt targetPrompt = new(text);

    // camp.pas:271-299 NoncombatCastMenu.
    private IEnumerable<bool> CastFlow(IndexedCanvas canvas)
    {
        var character = state.Current;
        if (character is null)
        {
            yield break;
        }
        noncombatTarget = -1;
        if (CampRules.CanDoSpellActivity(character, SpellActivity.Cast, state.AntiMagic) is { } refusal)
        {
            BeginMessage(canvas, refusal);
            yield return true;
            yield break;
        }
        var needsRedraw = false;
        spellIndex = -1;
        byte spell;
        do
        {
            if (BeginSpellMenu(canvas, SpellRules.ListMode.Memorized, 1))
            {
                yield return true;
            }
            spell = pickedSpell;
            if (spell != 0)
            {
                needsRedraw = true;
                CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                foreach (var step in CastOne(canvas, spell))
                {
                    yield return step;
                }
            }
            else if (listNotEmpty)
            {
                needsRedraw = true;
            }
            else
            {
                BeginMessage(canvas, NoSpellsMessage);
                yield return true;
            }
        }
        while (spell != 0);
        RedrawRequested = needsRedraw;
    }

    // magic.pas:CastSpell (992-1085) outside a fight, with NoncombatCastTargetMenu.
    private IEnumerable<bool> CastOne(IndexedCanvas canvas, byte spell)
    {
        BeginWork(canvas);
        var caster = work!;
        var index = Math.Max(state.CurrentIndex, 0);
        var self = caster.Creatures[index];
        caster.Engine.State.CurrentCreature = self;
        caster.Engine.State.UsingItem = castingFromItem;
        castDone = false;
        caster.Engine.State.SpellTargets.Clear();
        var row = SpellTable.Get(spell) ?? default;
        void Lose() => caster.Engine.Services.RemoveSpell(self, spell);
        if (row.CampTarget == 0)
        {
            // magic.pas:1004-1017: a spell asks to lose it, an item asks to use it anyway.
            // DECIDED (user, 2026-12-24): the window is cleared first, so the two lines do not blend into the spell list behind them (DKK
            // camp.pas:288 Border.ClearBox(1, 17, 38, 22), as CoK camp.pas:298).
            DkkFrames.ClearBox(canvas, 1, 17, 38, 22);
            text.DisplayString(canvas, 1, 19, LightGreen, 0, castingFromItem ? ThatItem : SpellNames.Get(spell));
            text.DisplayString(canvas, 1, 20, LightGreen, 0, castingFromItem ? CombatOnlyItem : CantCastHere);
            // PORT DEFECT: DKK magic.pas:1008-1017 YesNoMenu(loseQuery, yesKey) starts on Yes; DECIDED (user, 2026-12-24): both games start
            // on No, which is safer (Enter alone does not lose the spell).
            menu.OpenYesNo(canvas, castingFromItem ? UseItemQuery : LoseQuery, 1);
            mode = Mode.Question;
            yield return true;
            var lose = questionYes;
            castDone = caster.Caster.CastSpell(spell, false, false, () => false, () => false, Lose, () => lose);
        }
        else
        {
            // PrintCastSpellMsg(character, castsText, spellId), outside a fight; magic.pas:1021 leaves it out when using an item.
            if (!castingFromItem)
            {
                CanvasText.ClearRect(canvas, 1, 18, 38, 22);
                panel.DisplayCreatureName(canvas, self.Character, 1, 19, false, state.Interface);
                text.DisplayString(canvas, self.Character.Identity.Name.Length + 2, 19, LightGreen, 0, CastsText);
                text.DisplayString(canvas, 1, 20, LightGreen, 0, SpellNames.Get(spell));
                pause.TextDelay = state.TextDelay;
                pause.PauseOnly();
                clearAfterPause = true;
                mode = Mode.Pause;
                yield return true;
            }
            var chosen = new List<int>();
            switch (row.CampTarget)
            {
                case 1:
                    chosen.Add(index);
                    break;
                case 2:
                    // CharHlp.DisplayNoncombatInterface, then SelectChar.
                    RedrawRequested = true;
                    afterRedraw = c => Resume(c);
                    mode = Mode.Pause;
                    yield return true;
                    targetCursor = noncombatTarget >= 0 ? noncombatTarget : index;
                    noncombatTarget = targetCursor;
                    foreach (var step in ChooseTargetFlow(canvas, TargetPrompt))
                    {
                        yield return step;
                    }
                    if (targetOutcome == PartyTargetAnswer.Select)
                    {
                        noncombatTarget = targetCursor;
                        chosen.Add(targetCursor);
                    }
                    else
                    {
                        noncombatTarget = -1;
                    }
                    break;
                case 3:
                    chosen.AddRange(Enumerable.Range(0, caster.Creatures.Count));
                    break;
            }
            if (chosen.Count > 0)
            {
                foreach (var target in chosen)
                {
                    caster.Engine.State.SpellTargets.Add(caster.Creatures[target]);
                }
                // The handler's messages (magic.pas: PrintCreatureMessage and PrintNameStringAnim outside a fight) are shown after the cast.
                var shown = new List<(RoundCreature Who, string Text)>();
                var previous = caster.Engine.Messages;
                caster.Engine.Messages = new CollectedMessages(shown);
                castDone = caster.Caster.CastSpell(spell, false, false, () => true, () => false, Lose, () => false);
                caster.Engine.Messages = previous;
                foreach (var (who, line) in shown)
                {
                    BeginMessage(canvas, who.Character, line);
                    yield return true;
                }
            }
        }
        caster.Commit();
        PartyPanel.ClearMessageWindow(canvas, state.Interface);
    }

    // The engine's messages for the cast, in the order they were made; the combat-only spell line is not shown outside a fight.
    private sealed class CollectedMessages(List<(RoundCreature Who, string Text)> messages) : ICombatMessages
    {
        public void CreatureMessage(RoundCreature creature, string text, bool pause) => messages.Add((creature, text));

        public void NameAnimation(RoundCreature creature, bool effect, string text) => messages.Add((creature, text));

        public void SpellLine(string text)
        {
        }
    }

    // charhlp.pas:1685-1713: Select ends the choice, Escape cancels, the down and up arrows move the cursor round the party.
    // viewchar.pas:682-703 and charhlp.pas:1685-1713: Down and Up move the party highlight until a member is chosen or Escape gives up.
    private IEnumerable<bool> ChooseTargetFlow(IndexedCanvas canvas, string question)
    {
        do
        {
            panel.DisplayParty(canvas, state.Party, targetCursor, state.Interface, false);
            targetPrompt.Open(canvas, question);
            mode = Mode.Target;
            yield return true;
        }
        while (targetOutcome is PartyTargetAnswer.Previous or PartyTargetAnswer.Next or PartyTargetAnswer.None);
    }

    private void TargetAnswer(IndexedCanvas canvas, PartyTargetAnswer answer)
    {
        // A click that answers nothing leaves the prompt as it is.
        if (answer == PartyTargetAnswer.None && targetPrompt.IsOpen)
        {
            return;
        }
        var count = state.Party.Count;
        targetOutcome = answer;
        if (answer == PartyTargetAnswer.Next && count > 0)
        {
            targetCursor = targetCursor + 1 >= count ? 0 : targetCursor + 1;
        }
        else if (answer == PartyTargetAnswer.Previous && count > 0)
        {
            targetCursor = targetCursor <= 0 ? count - 1 : targetCursor - 1;
        }
        Resume(canvas);
    }
}
