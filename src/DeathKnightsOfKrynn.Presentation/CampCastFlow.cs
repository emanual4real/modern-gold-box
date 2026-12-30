using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Magic;
using DeathKnightsOfKrynn.Formats.Scripting;
using Krynn.Core.Magic;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>The camp's Cast on the shared <see cref="CastScreen"/>, over DKK's spell list and caster; the rules run in
/// <see cref="SpellCaster.CastSpell"/> with the player's answers already known.</summary>
public sealed partial class CampMenu
{
    private CastScreen? cast;
    private Action<IndexedCanvas>? castEnd;
    private bool castDone;
    private byte scrollSpell;

    private CastScreen Cast => cast ??= new CastScreen(text, panel, new CastHost(this));

    // camp.pas:271-299 NoncombatCastMenu.
    private void StartCast(IndexedCanvas canvas, Action<IndexedCanvas> then)
    {
        if (state.Current is null)
        {
            then(canvas);
            return;
        }
        castEnd = then;
        mode = Mode.Cast;
        Cast.Open(canvas);
        CastAnswered(canvas);
    }

    // viewchar.pas:762-830 UseItem on a scroll: its list, the reading check and the cast; castDone and scrollSpell say what was used up.
    private void StartScroll(IndexedCanvas canvas, int itemIndex, Action<IndexedCanvas> then)
    {
        currentScrollIndex = itemIndex;
        castEnd = c =>
        {
            currentScrollIndex = null;
            then(c);
        };
        mode = Mode.Cast;
        Cast.OpenScroll(canvas);
        CastAnswered(canvas);
    }

    // magic.pas:CastSpell for a spell already chosen; castDone says whether it was used up.
    private void StartSpell(IndexedCanvas canvas, byte spell, bool fromItem, Action<IndexedCanvas> then)
    {
        BeginWork();
        castEnd = then;
        mode = Mode.Cast;
        Cast.OpenSpell(canvas, new CastSpellAttempt(this, spell, fromItem), fromItem);
        CastAnswered(canvas);
    }

    private int targetCursor;
    private PartyTargetAnswer targetOutcome;
    private readonly PartyTargetPrompt targetPrompt = new(text);

    // After a key, a click or time: the host draws the interface when asked, and the camp takes over once the screen has closed.
    private void CastAnswered(IndexedCanvas canvas)
    {
        if (cast is { WantsInterface: true })
        {
            RedrawRequested = true;
            afterRedraw = c =>
            {
                mode = Mode.Cast;
                cast.InterfaceRedrawn(c);
                CastAnswered(c);
            };
            mode = Mode.Pause;
            return;
        }
        if (cast is { IsOpen: true } || castEnd is not { } then)
        {
            return;
        }
        castEnd = null;
        castDone = cast?.Done ?? false;
        // CharHlp.DisplayNoncombatInterface, when the screen drew the spell list over it.
        if (cast?.NeedsRedraw == true)
        {
            RedrawRequested = true;
        }
        then(canvas);
    }

    // One chosen spell with the caster as the current creature.
    private sealed class CastSpellAttempt(CampMenu owner, byte spell, bool fromItem, Item? scroll = null) : ICastSpell
    {
        private byte CampTarget => (SpellTable.Get(spell) ?? default).CampTarget;

        private CampWork Work => owner.work!;

        public string Name => SpellNames.Get(spell);

        public CastTargeting Targeting => CampTarget switch
        {
            0 => CastTargeting.CombatOnly,
            1 => CastTargeting.Caster,
            2 => CastTargeting.OneMember,
            _ => CastTargeting.Party,
        };

        public bool AsksFlame => spell == FireShield && Self().Character.Combat.QuickFight == 0;

        public bool Miscasts() => false;

        // viewchar.pas:796-804: by a mage or cleric, or three times in four by a thief above level 9.
        public bool ReadFails() =>
            scroll is not null && !ItemUseRules.MayCast(owner.St.Current!, scroll, () => Work.Engine.Roll(1, 100));

        public void Lose() => Run([], null, loseSpell: true);

        public bool UseAnyway() => Run([], null, acceptItem: true).Done;

        public CastOutcome Cast(IReadOnlyList<int> targets, int? flame) => Run(targets, flame);

        private RoundCreature Self() => Work.Creatures[Math.Max(owner.St.CurrentIndex, 0)];

        private CastOutcome Run(IReadOnlyList<int> targets, int? flame, bool loseSpell = false, bool acceptItem = false)
        {
            var caster = Work;
            var self = Self();
            caster.Engine.State.CurrentCreature = self;
            caster.Engine.State.UsingItem = fromItem;
            caster.Engine.State.SpellTargets.Clear();
            foreach (var target in targets)
            {
                caster.Engine.State.SpellTargets.Add(caster.Creatures[target]);
            }
            // The handler's messages (magic.pas: PrintCreatureMessage and PrintNameStringAnim outside a fight) are shown after the cast.
            var shown = new List<(RoundCreature Who, string Text)>();
            var previous = caster.Engine.Messages;
            caster.Engine.Messages = new CollectedMessages(shown);
            caster.Caster.FlameChoice = () => flame ?? -1;
            var done = caster.Caster.CastSpell(
                spell, false, false, () => targets.Count > 0, () => false,
                () => caster.Engine.Services.RemoveSpell(self, spell), () => loseSpell || acceptItem);
            caster.Caster.FlameChoice = null;
            caster.Engine.Messages = previous;
            caster.Commit();
            return new(done, [.. shown.Select(message => ((IPartyMember)message.Who.Character, message.Text))]);
        }
    }

    private const byte FireShield = 85;

    private sealed class CastHost(CampMenu owner) : ICastScreenHost
    {
        private SpellList? spells;

        public IReadOnlyList<IPartyMember> Party => owner.St.Party;

        public int CasterIndex => Math.Max(owner.St.CurrentIndex, 0);

        public byte TextDelay => owner.St.TextDelay;

        public InterfaceState Interface => owner.St.Interface;

        public string? Refusal() => CampRules.CanDoSpellActivity(owner.St.Current!, SpellActivity.Cast, owner.St.AntiMagic);

        public IReadOnlyList<VerticalMenuRow>? List()
        {
            spells = owner.SpellList(
                owner.currentScrollIndex is null ? SpellRules.ListMode.Memorized : SpellRules.ListMode.CurrentScroll);
            return spells is null ? null : [.. spells.Rows.Select(row => new VerticalMenuRow(row.Name, row.Heading))];
        }

        public void DrawListFrame(IndexedCanvas canvas) => owner.Frm.DrawTitleInset(canvas, owner.St.MoonPhases);

        public ICastSpell Pick(int entry)
        {
            owner.BeginWork();
            var spell = spells!.EntrySpellIds[entry];
            if (owner.currentScrollIndex is not { } item)
            {
                return new CastSpellAttempt(owner, spell, fromItem: false);
            }
            owner.scrollSpell = spell;
            return new CastSpellAttempt(owner, spell, fromItem: true, owner.St.Current!.Items[item]);
        }

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            owner.Pnl.DisplayParty(
                canvas, owner.St.Party, member < 0 ? owner.St.CurrentIndex : member, owner.St.Interface, false);
    }

    private SpellList? SpellList(SpellRules.ListMode listMode)
    {
        var generated = SpellRules.GenerateSpellList(
            state.Current!, listMode, state.Interface == InterfaceState.InCombat, state.BaseItems!, currentScrollIndex);
        state.Current = generated.Character;
        return generated.List;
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
