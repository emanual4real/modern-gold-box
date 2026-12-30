using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>Whom a camp spell is cast on (the spell table's camp target).</summary>
public enum CastTargeting
{
    /// <summary>The spell cannot be cast outside a fight.</summary>
    CombatOnly,
    Caster,
    OneMember,
    Party,
}

/// <summary>What a cast made: whether the spell or item was used up, and the messages about members, in order.</summary>
public sealed record CastOutcome(bool Done, IReadOnlyList<(IPartyMember Who, string Text)> Messages)
{
    public static CastOutcome Nothing { get; } = new(false, []);
}

/// <summary>One spell chosen for casting, over one game's rules.</summary>
public interface ICastSpell
{
    string Name { get; }

    CastTargeting Targeting { get; }

    /// <summary>Fire Shield: the caster picks a hot or a cold shield.</summary>
    bool AsksFlame { get; }

    /// <summary>Rolled before the cast; true when it miscasts, and then nothing is cast or spent.</summary>
    bool Miscasts();

    /// <summary>Rolled before a scroll's spell is cast; true when the reader cannot read it ("oops!"), and then nothing is spent.</summary>
    bool ReadFails() => false;

    /// <summary>Casts on the party members at <paramref name="targets"/>. <paramref name="flame"/> is 0 hot, 1 cold, null to give the shield up.</summary>
    CastOutcome Cast(IReadOnlyList<int> targets, int? flame);

    /// <summary>"Lose it?" was answered Yes: the combat-only spell is spent.</summary>
    void Lose();

    /// <summary>"Use it?" was answered Yes for a combat-only item; true when it is used up.</summary>
    bool UseAnyway();
}

/// <summary>The current member's memorized spells in one game, and the parts of the screen the game draws itself.</summary>
public interface ICastScreenHost
{
    IReadOnlyList<IPartyMember> Party { get; }

    int CasterIndex { get; }

    /// <summary>How long a message stays, in tenths of a second.</summary>
    byte TextDelay { get; }

    InterfaceState Interface { get; }

    /// <summary>Why the member cannot cast (camp.pas:CanDoSpellActivity), or null.</summary>
    string? Refusal();

    /// <summary>The memorized spells by level, or null when there are none.</summary>
    IReadOnlyList<VerticalMenuRow>? List();

    void DrawListFrame(IndexedCanvas canvas);

    /// <summary>The spell of an entry of the last <see cref="List"/>, its headings not counted.</summary>
    ICastSpell Pick(int entry);

    /// <summary>The party list with <paramref name="member"/> highlighted as the target.</summary>
    void ShowTarget(IndexedCanvas canvas, int member);
}

/// <summary>
/// The camp's Cast: camp.pas:NoncombatCastMenu (CoK 281-309, DKK 271-295), magic.pas:CastSpell's camp half (CoK 907-985, DKK 992-1085),
/// NoncombatCastTargetMenu and charhlp.pas:SelectChar, built from DKK's screen. Each Pascal procedure waits on menus, so each is an
/// iterator that yields at a wait and is resumed by the answer. The host feeds it keys, clicks and time until <see cref="IsOpen"/> is
/// false.
/// </summary>
// PORT DEFECT: magic.pas:CastSpell runs the handler while it still has the camp's screens open and shows each message as it happens;
// here the handler's messages are shown one after another when it has finished.
public sealed class CastScreen(CanvasText text, PartyRosterPanel panel, ICastScreenHost host)
{
    public const string ChooseSpellQuery = "Choose Spell:";
    public const string CastWord = "Cast";
    public const string MemoryTitle = "Spells in Memory";
    public const string ScrollTitle = "Spells on Scroll";
    public const string OopsMessage = "oops!";
    public const string NoSpellsMessage = "has no spells memorized";
    public const string CastsText = "casts";
    public const string MiscastsText = "miscasts";
    // DECIDED (user, 2026-12-27, CA-30): DKK's capitals in both games; CoK magic.pas:922-930 says "can't be cast here..." and "That Item".
    public const string CantCastHere = "Can't be cast here...";
    public const string LoseQuery = "Lose it? ";
    public const string ThatItem = "That item";
    public const string CombatOnlyItem = "Is a combat-only item...";
    public const string UseItemQuery = "Use it? ";
    public const string TargetQuery = "cast spell on whom";
    public const string FlameQuery = "Flame type: ";
    public const string FlameWords = "Hot Cold";
    public const string AbortQuery = "Abort spell? ";

    private const byte LightGreen = 10;
    private const byte Escape = 27;

    private enum Wait
    {
        None,
        List,
        Question,
        Flame,
        Target,
        Pause,
        Interface,
    }

    private readonly HorizontalMenuView menu = new(text, new HorizontalMenu());
    private readonly MenuClickContext listClick = new() { Interface = InterfaceState.Camping };
    private readonly MessagePause pause = new(text);
    private readonly PartyTargetPrompt prompt = new(text);
    private VerticalMenuView? vertical;
    private IEnumerator<bool>? flow;
    private Wait wait;
    private bool yes;
    private int? flameChoice;
    private PartyTargetAnswer targetAnswer;
    private int lastTarget = -1;
    private int target;
    private IReadOnlyList<VerticalMenuRow>? rows;
    private bool viewOnly;
    private int index;
    private int top;
    private int? picked;
    private (string Query, int Default) question;

    private VerticalMenuView List => vertical ??= new VerticalMenuView(text, menu, listClick);

    public bool IsOpen => flow is not null;

    /// <summary>True when the screen drew over the interface, so it has to be drawn again (CharHlp.DisplayNoncombatInterface).</summary>
    public bool NeedsRedraw { get; private set; }

    /// <summary>
    /// True while the screen waits for the host to draw the interface before the target is chosen; the host then calls
    /// <see cref="InterfaceRedrawn"/>.
    /// </summary>
    public bool WantsInterface => wait == Wait.Interface;

    /// <summary>True when the last single cast used up its spell or item.</summary>
    public bool Done { get; private set; }

    /// <summary>True while the spell list's frame is what is on screen, in place of the interface.</summary>
    public bool ListShown { get; private set; }

    /// <summary>True once the interface has been drawn again for a target choice, over whatever the screen was opened on.</summary>
    public bool InterfaceShown { get; private set; }

    /// <summary>
    /// viewchar.pas:UseItem on a scroll: the host's <see cref="ICastScreenHost.List"/> once, the reading check, and the cast.
    /// </summary>
    public void OpenScroll(IndexedCanvas canvas) => Start(canvas, ScrollFlow(canvas));

    /// <summary>The memorized spells to look at, until Exit (PoR OVL19.PAS:332-376, the View menu's Spells).</summary>
    public void OpenMemorized(IndexedCanvas canvas) => Start(canvas, MemorizedFlow(canvas));

    /// <summary>camp.pas:NoncombatCastMenu: the memorized spells, again after each cast, until Exit.</summary>
    public void Open(IndexedCanvas canvas) => Start(canvas, CastFlow(canvas));

    /// <summary>
    /// magic.pas:CastSpell for one spell already chosen: from a scroll or another item (viewchar.pas:UseItem, with
    /// <paramref name="fromItem"/>), or the treasure menu's Detect.
    /// </summary>
    public void OpenSpell(IndexedCanvas canvas, ICastSpell spell, bool fromItem) => Start(canvas, CastOne(canvas, spell, fromItem));

    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (wait)
        {
            case Wait.List:
                if (List.PressKey(canvas, key, extended) is { } result)
                {
                    Picked(canvas, result);
                }
                break;
            case Wait.Question or Wait.Flame:
                if (menu.PressKey(canvas, key, extended) is { } answer)
                {
                    Answered(canvas, answer, menu.Menu.ExtendedKey);
                }
                break;
            case Wait.Target:
                TargetAnswered(prompt.PressKey(canvas, key, extended));
                break;
        }
    }

    /// <summary>A click at a character cell.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (wait)
        {
            case Wait.List:
                if (List.PressClick(canvas, column, row, listClick) is { } result)
                {
                    Picked(canvas, result);
                }
                break;
            case Wait.Question or Wait.Flame:
                if (menu.PressClick(canvas, column, row, listClick) is { } click)
                {
                    Answered(canvas, click.Value, click.Extended);
                }
                break;
            case Wait.Target:
                TargetAnswered(prompt.PressClick(canvas, column, row));
                break;
        }
    }

    /// <summary>Time passes: a message's pause runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait != Wait.Pause)
        {
            return;
        }
        pause.Advance(canvas, elapsedMilliseconds);
        if (pause.IsWaiting)
        {
            return;
        }
        PartyRosterPanel.ClearMessageWindow(canvas, host.Interface);
        Resume();
    }

    public void InterfaceRedrawn(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait == Wait.Interface)
        {
            InterfaceShown = true;
            Resume();
        }
    }

    private void Start(IndexedCanvas canvas, IEnumerable<bool> steps)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        NeedsRedraw = false;
        ListShown = false;
        InterfaceShown = false;
        Done = false;
        viewOnly = false;
        flow = steps.GetEnumerator();
        Resume();
    }

    private void Resume()
    {
        wait = Wait.None;
        if (flow is not null && !flow.MoveNext())
        {
            flow = null;
        }
    }

    private void Picked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        if (result.Key != 0 && result.Key != Escape)
        {
            // Another key: the source's repeat reopens the menu.
            OpenList(canvas, false);
            return;
        }
        index = List.Index;
        top = List.Top;
        picked = result.Key == 0 && result.Row is { } row && rows is not null ? rows.Take(row).Count(r => !r.Heading) : null;
        Resume();
    }

    private void Answered(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (wait == Wait.Flame)
        {
            flameChoice = !extended && answer is 0 or 1 ? answer : null;
        }
        else if (extended)
        {
            // YesNoMenu asks again on Escape or an arrow (menucore.pas:742-752).
            menu.OpenYesNo(canvas, question.Query, question.Default);
            return;
        }
        else
        {
            yes = answer == 0;
        }
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        Resume();
    }

    private void TargetAnswered(PartyTargetAnswer answer)
    {
        // A click that answers nothing leaves the prompt as it is.
        if (answer == PartyTargetAnswer.None && prompt.IsOpen)
        {
            return;
        }
        var count = host.Party.Count;
        targetAnswer = answer;
        if (answer == PartyTargetAnswer.Next && count > 0)
        {
            target = target + 1 >= count ? 0 : target + 1;
        }
        else if (answer == PartyTargetAnswer.Previous && count > 0)
        {
            target = target <= 0 ? count - 1 : target - 1;
        }
        Resume();
    }

    private void OpenList(IndexedCanvas canvas, bool redraw)
    {
        menu.Menu.EnableChoices(0);
        menu.Menu.SelectedChoice = 1;
        var result = List.Open(
            canvas, viewOnly ? "" : ChooseSpellQuery, viewOnly ? "" : CastWord, rows!, 1, 5, 38, 22, true,
            viewOnly ? -1 : 0, top, index, redraw);
        wait = result is null ? Wait.List : Wait.None;
    }

    // charhlp.pas:PrintCreatureMessage(member, message, 10, True): the name and the message, a pause, and the window cleared.
    private void Message(IndexedCanvas canvas, IPartyMember who, string message)
    {
        panel.PrintCreatureMessage(canvas, who, message, host.Interface);
        Pause();
    }

    // magic.pas:PrintCastSpellMsg outside a fight.
    private void SpellLine(IndexedCanvas canvas, string verb, string spell)
    {
        var caster = host.Party[host.CasterIndex];
        CanvasText.ClearRect(canvas, 1, 18, 38, 22);
        panel.DisplayCreatureName(canvas, caster, 1, 19, false, host.Interface);
        text.DisplayString(canvas, caster.Name.Length + 2, 19, LightGreen, 0, verb);
        text.DisplayString(canvas, 1, 20, LightGreen, 0, spell);
        Pause();
    }

    private void Pause()
    {
        pause.TextDelay = host.TextDelay;
        pause.PauseOnly();
        wait = Wait.Pause;
    }

    private void Ask(IndexedCanvas canvas, string query, int defaultChoice)
    {
        question = (query, defaultChoice);
        menu.OpenYesNo(canvas, query, defaultChoice);
        wait = Wait.Question;
    }

    // camp.pas:NoncombatCastMenu.
    private IEnumerable<bool> CastFlow(IndexedCanvas canvas)
    {
        if (host.Refusal() is { } refusal)
        {
            Message(canvas, host.Party[host.CasterIndex], refusal);
            yield return true;
            yield break;
        }
        var needsRedraw = false;
        lastTarget = -1;
        index = 0;
        top = 0;
        while (true)
        {
            rows = host.List();
            if (rows is null)
            {
                Message(canvas, host.Party[host.CasterIndex], NoSpellsMessage);
                yield return true;
                break;
            }
            needsRedraw = true;
            DrawList(canvas, MemoryTitle);
            if (wait == Wait.List)
            {
                yield return true;
            }
            if (picked is not { } entry)
            {
                break;
            }
            CanvasText.ClearRect(canvas, 1, 17, 38, 22);
            foreach (var step in CastOne(canvas, host.Pick(entry), fromItem: false))
            {
                yield return step;
            }
        }
        NeedsRedraw = needsRedraw;
    }

    private IEnumerable<bool> MemorizedFlow(IndexedCanvas canvas)
    {
        rows = host.List();
        if (rows is null)
        {
            yield break;
        }
        viewOnly = true;
        NeedsRedraw = true;
        index = 0;
        top = 0;
        DrawList(canvas, MemoryTitle);
        if (wait == Wait.List)
        {
            yield return true;
        }
    }

    private void DrawList(IndexedCanvas canvas, string title)
    {
        host.DrawListFrame(canvas);
        ListShown = true;
        panel.DisplayCreatureName(canvas, host.Party[host.CasterIndex], 1, 1, true, host.Interface);
        text.DisplayString(canvas, host.Party[host.CasterIndex].Name.Length + 4, 1, LightGreen, 0, title);
        picked = null;
        OpenList(canvas, true);
    }

    // viewchar.pas:UseItem (CoK 760-817): SpellMenu(2), the class and thief check, then CastSpell with the item.
    private IEnumerable<bool> ScrollFlow(IndexedCanvas canvas)
    {
        rows = host.List();
        if (rows is null)
        {
            yield break;
        }
        NeedsRedraw = true;
        index = 0;
        top = 0;
        lastTarget = -1;
        DrawList(canvas, ScrollTitle);
        if (wait == Wait.List)
        {
            yield return true;
        }
        if (picked is not { } entry)
        {
            yield break;
        }
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        var spell = host.Pick(entry);
        if (spell.ReadFails())
        {
            Message(canvas, host.Party[host.CasterIndex], OopsMessage);
            yield return true;
            yield break;
        }
        foreach (var step in CastOne(canvas, spell, fromItem: true))
        {
            yield return step;
        }
    }

    // magic.pas:CastSpell outside a fight, with NoncombatCastTargetMenu.
    private IEnumerable<bool> CastOne(IndexedCanvas canvas, ICastSpell spell, bool fromItem)
    {
        if (spell.Targeting == CastTargeting.CombatOnly)
        {
            // magic.pas:1004-1017: a spell asks to lose it, an item asks to use it anyway.
            // DECIDED (user, 2026-12-24): the window is cleared first, so the two lines do not blend into the spell list behind them (DKK
            // camp.pas:288 Border.ClearBox(1, 17, 38, 22), as CoK camp.pas:298).
            CanvasText.ClearRect(canvas, 1, 17, 38, 22);
            text.DisplayString(canvas, 1, 19, LightGreen, 0, fromItem ? ThatItem : spell.Name);
            text.DisplayString(canvas, 1, 20, LightGreen, 0, fromItem ? CombatOnlyItem : CantCastHere);
            // DECIDED (user, 2026-12-24, CA-13): both games start on No (DKK magic.pas:1008-1017 starts on Yes).
            Ask(canvas, fromItem ? UseItemQuery : LoseQuery, 1);
            yield return true;
            if (yes && fromItem)
            {
                Done = spell.UseAnyway();
            }
            else if (yes)
            {
                spell.Lose();
            }
            PartyRosterPanel.ClearMessageWindow(canvas, host.Interface);
            yield break;
        }

        if (spell.Miscasts())
        {
            SpellLine(canvas, MiscastsText, spell.Name);
            yield return true;
            yield break;
        }
        // magic.pas:1021: no "casts" line when using an item.
        if (!fromItem)
        {
            SpellLine(canvas, CastsText, spell.Name);
            yield return true;
        }

        var targets = new List<int>();
        switch (spell.Targeting)
        {
            case CastTargeting.Caster:
                targets.Add(host.CasterIndex);
                break;
            case CastTargeting.Party:
                targets.AddRange(Enumerable.Range(0, host.Party.Count));
                break;
            default:
                // CharHlp.DisplayNoncombatInterface, then SelectChar from the last target.
                // DECIDED (user, 2026-12-24, CA-12): DKK's picker in both games (CoK charhlp.pas:1704 'Select Exit' under 'Cast Spell on
                // whom'; DKK charhlp.pas:1668-1704); Escape cancels.
                ListShown = false;
                wait = Wait.Interface;
                yield return true;
                target = lastTarget >= 0 ? lastTarget : host.CasterIndex;
                do
                {
                    host.ShowTarget(canvas, target);
                    prompt.Open(canvas, TargetQuery);
                    wait = Wait.Target;
                    yield return true;
                }
                while (targetAnswer is PartyTargetAnswer.Previous or PartyTargetAnswer.Next or PartyTargetAnswer.None);
                host.ShowTarget(canvas, -1);
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                if (targetAnswer == PartyTargetAnswer.Select)
                {
                    lastTarget = target;
                    targets.Add(target);
                }
                else
                {
                    lastTarget = -1;
                }
                break;
        }

        if (targets.Count == 0)
        {
            PartyRosterPanel.ClearMessageWindow(canvas, host.Interface);
            yield break;
        }

        flameChoice = null;
        if (spell.AsksFlame)
        {
            // magic.pas:SpellFireShield (CoK 2182-2203, DKK 2407-2430): until a flame is picked or the spell given up.
            while (flameChoice is null)
            {
                menu.Menu.EnableChoices(1);
                menu.Menu.SelectedChoice = 1;
                menu.Open(canvas, FlameQuery, FlameWords, true);
                wait = Wait.Flame;
                yield return true;
                if (flameChoice is null)
                {
                    // DECIDED (user, 2026-12-24, CA-17): starts on No.
                    Ask(canvas, AbortQuery, 1);
                    yield return true;
                    if (yes)
                    {
                        break;
                    }
                }
            }
        }

        var outcome = spell.Cast(targets, flameChoice);
        Done = outcome.Done;
        foreach (var (who, line) in outcome.Messages)
        {
            Message(canvas, who, line);
            yield return true;
        }
        PartyRosterPanel.ClearMessageWindow(canvas, host.Interface);
    }
}
