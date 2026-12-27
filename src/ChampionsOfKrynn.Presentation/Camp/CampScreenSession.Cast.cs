using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Characters;
using Krynn.Core.Magic;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Camp;

/// <summary>What the shared <see cref="CastScreen"/> is to run.</summary>
public enum CampCastKind
{
    /// <summary>The camp's or the map's Cast: the memorized spells (<see cref="CastScreen.Open"/>).</summary>
    Memory,

    /// <summary>View, Items, Use on a scroll (<see cref="CastScreen.OpenScroll"/>).</summary>
    Scroll,

    /// <summary>View, Items, Use on another item (<see cref="CastScreen.OpenSpell"/> with <see cref="CampScreenSession.ItemSpell"/>).</summary>
    Item,
}

public sealed partial class CampScreenSession
{
    private CastHost? castHost;
    private IReadOnlyList<SpellCastSelection> itemEntries = [];
    // An item cast the port could not make (no item catalog); the item menu shows the reason.
    private string? castFailure;
    private int castTarget = -1;

    /// <summary>The camp's side of the shared <see cref="CastScreen"/>, up while <see cref="Mode"/> is Cast.</summary>
    public ICastScreenHost CastScreenHost => castHost ??= new CastHost(this);

    public CampCastKind CastKind { get; private set; }

    /// <summary>The spell of the effect item being used, when <see cref="CastKind"/> is Item.</summary>
    public ICastSpell ItemSpell => new CampSpell(this, itemEntries[0]);

    /// <summary>
    /// The party member highlighted in the roster while a camp spell picks its target (charhlp.pas:1700 DisplayParty(selection));
    /// null outside that picker. The caster stays the current character.
    /// </summary>
    public Character? CastTargetHighlight =>
        Mode == CampScreenMode.Cast && castTarget >= 0 && castTarget < Session.Party.Members.Count
            ? Session.Party.Members[castTarget]
            : null;

    /// <summary>The item sheet, which an effect item's prompts and messages show over (viewchar.pas:782-813); null otherwise.</summary>
    public CharacterViewSession? ItemUseSheet =>
        Mode == CampScreenMode.Cast && CastKind == CampCastKind.Item ? itemUseView : null;

    private void BeginCast()
    {
        if (Session.Party.Current is null)
        {
            Status = "The party has no current character.";
            return;
        }
        StartCast(CampCastKind.Memory);
    }

    private void StartCast(CampCastKind kind)
    {
        CastKind = kind;
        castTarget = -1;
        Status = string.Empty;
        CampEntryMessageVisible = false;
        Mode = CampScreenMode.Cast;
    }

    /// <summary>
    /// The shared screen has closed, or there is none to show (no font): back to the item menu, the map or the Magic menu.
    /// </summary>
    public void LeaveCast(bool needsRedraw)
    {
        if (Mode != CampScreenMode.Cast)
        {
            return;
        }
        castTarget = -1;
        if (itemUseView is not null)
        {
            // viewchar.pas:774-775 and magic.pas:974-975 print nothing when the item menu returns.
            ReturnToItemUseView(castFailure);
            return;
        }
        if (MapCommand == CampMapCommand.Cast)
        {
            // camp.pas:296-308 NoncombatCastMenu's needsRedraw.
            MapCommandRedraw = needsRedraw;
        }
        Selection = 0;
        Mode = CampScreenMode.Magic;
    }

    // CoK's memorized or scroll spells as the shared screen asks for them; CampCastCommand runs the rules.
    private sealed class CastHost(CampScreenSession owner) : ICastScreenHost
    {
        private IReadOnlyList<(SpellCastSelection Selection, byte Count)> entries = [];

        public IReadOnlyList<IPartyMember> Party =>
            [.. owner.Session.Party.Members.Select(member => (IPartyMember)new PartyMemberView(member))];

        public int CasterIndex => Math.Max(owner.Session.Party.Members.ToList().IndexOf(owner.Session.Party.Current!), 0);

        public byte TextDelay => (byte)owner.Session.Options.GameDelay;

        public InterfaceState Interface => InterfaceState.Camping;

        public string? Refusal()
        {
            // camp.pas:CanDoSpellActivity, lines 263-278. A scroll or item does not ask.
            var policy = SpellActivityPolicy.Check(owner.Session.Party.Current!, SpellActivity.Cast, owner.AntiMagicArea);
            return policy.Allowed ? null : policy.FailureReason;
        }

        // magic.pas:655-660: each level under its heading, the spells two spaces in with their (n) repeat counts.
        public IReadOnlyList<VerticalMenuRow>? List()
        {
            entries = owner.CastKind == CampCastKind.Scroll
                ? [.. owner.itemEntries.Select(entry => (entry, (byte)1))]
                : [.. new SpellCastSelectionBuilder()
                    .Build(owner.Session.Party.Current!, inCombat: false)
                    .Where(entry => entry.Source.Kind == SpellCastSourceKind.Memorized)
                    .GroupBy(entry => entry.Spell)
                    .OrderBy(group => SpellDefinition(group.Key).Level)
                    .Select(group => (group.First(), checked((byte)group.Count())))];
            if (entries.Count == 0)
            {
                return null;
            }
            var rows = new List<VerticalMenuRow>();
            byte? lastLevel = null;
            foreach (var (selection, count) in entries)
            {
                var definition = SpellDefinition(selection.Spell);
                if (lastLevel != definition.Level)
                {
                    rows.Add(new(SpellMenuRow.Header(definition.Level).LevelName, true));
                    lastLevel = definition.Level;
                }
                rows.Add(new("  " + (count > 1 ? $"{definition.Name} ({count})" : definition.Name), false));
            }
            return rows;
        }

        // The frame's border is the text grid's; the list's inside starts blank.
        public void DrawListFrame(IndexedCanvas canvas)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, 1);
            CanvasText.ClearRect(canvas, 1, 3, 38, 22);
        }

        public ICastSpell Pick(int entry) => new CampSpell(owner, entries[entry].Selection);

        public void ShowTarget(IndexedCanvas canvas, int member) => owner.castTarget = member;
    }

    // One chosen spell with the current character as the caster.
    private sealed class CampSpell(CampScreenSession owner, SpellCastSelection selection) : ICastSpell
    {
        private bool readChecked;

        private Character Caster => owner.Session.Party.Current!;

        private SpellDefinition Definition => SpellDefinition(selection.Spell);

        public string Name => Definition.Name;

        public CastTargeting Targeting => Definition.Targeting switch
        {
            0 => CastTargeting.CombatOnly,
            1 => CastTargeting.Caster,
            2 => CastTargeting.OneMember,
            _ => CastTargeting.Party,
        };

        public bool AsksFlame => selection.Spell.Kind == SpellKind.FireShield && Caster.Runtime.QuickFight == 0;

        public bool Miscasts() => owner.cast.RollsMiscast(Caster);

        // viewchar.pas:796-804 UseItem: the class and thief check comes after SpellMenu and before CastSpell.
        public bool ReadFails()
        {
            readChecked = ScrollCastingRules.CanUse(Caster, owner.random);
            return !readChecked;
        }

        public void Lose() => Run([Caster], new(LoseCombatOnlySpell: true));

        public bool UseAnyway() => Run([Caster], new(AcceptCombatOnlyItem: true)).CombatOnlyItemAccepted;

        public CastOutcome Cast(IReadOnlyList<int> targets, int? flame)
        {
            var members = owner.Session.Party.Members;
            var result = Run(
                [.. targets.Select(index => members[index])],
                new(
                    FireShieldHot: flame is { } chosen ? chosen == 0 : null,
                    AbortFireShield: AsksFlame && flame is null,
                    AnnounceCast: false,
                    MiscastChecked: true));
            var events = result.PresentationEvents ?? [];
            var messages = NoncombatCastMessages.Format(events, members)
                .Zip(events, (line, raised) => (
                    Who: (IPartyMember)new PartyMemberView(
                        members.FirstOrDefault(member => member.Identity.Id == (raised.Target ?? raised.Caster)) ?? Caster),
                    line.Detail))
                .Select(message => (message.Who, message.Detail))
                .ToList();
            // Only a failure the source cannot produce (e.g. a missing handler) has a reason and no message.
            if (!result.Succeeded && messages.Count == 0 && selection.Source.Kind == SpellCastSourceKind.Memorized)
            {
                messages.Add((new PartyMemberView(Caster), result.FailureReason ?? "The spell could not be cast."));
            }
            return new(result.Succeeded, messages);
        }

        private CampCastResult Run(IReadOnlyList<Character> targets, CampCastDecision decision)
        {
            var result = owner.cast.Execute(
                Caster, targets, selection.Spell, selection.Source, decision with { ScrollReadChecked = readChecked });
            if (selection.Source.Kind == SpellCastSourceKind.Item &&
                !result.Succeeded &&
                !result.CombatOnlyItemAccepted &&
                result.PresentationEvents is not { Count: > 0 })
            {
                owner.castFailure = result.FailureReason;
            }
            return result;
        }
    }
}
