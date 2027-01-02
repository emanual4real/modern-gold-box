using PoolOfRadiance.Formats.Saves;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Magic;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using ModernGoldBox.Core.Items;

namespace PoolOfRadiance.Presentation;

/// <summary>What the camp draws of the area behind it.</summary>
public interface IPoolCampView
{
    /// <summary>The windows, the view, the party list and the location line.</summary>
    void DrawCamp(IndexedCanvas canvas, int current);

    void DrawLocation(IndexedCanvas canvas);

    /// <summary>The area screen.</summary>
    void DrawArea(IndexedCanvas canvas);

    /// <summary>The windows, the script's picture of the shop or temple, and the party list.</summary>
    void DrawVisit(IndexedCanvas canvas, int current);

    /// <summary>The windows, the treasure picture and the party list, behind the treasure menu.</summary>
    void DrawLoot(IndexedCanvas canvas, int current);
}

/// <summary>
/// The camp (OVL15.PAS:MakeCamp), on the shared <see cref="CampScreens"/>.
/// </summary>
// DECIDED (user, 2026-12-27): the Krynn games' camp menu. OVL15.PAS:857-900 has no Fix, its Alter menu has Pics
// (lines 809-855, the monster pictures and portraits switches) and no difficulty Level.
public sealed partial class PoolOfRadianceFrontEnd
{
    private readonly RestTime restTime = new();
    private readonly RestProgress restProgress = new();
    private PoolRestingParty? resting;
    private CampScreens? camp;
    private IPoolCampView? campView;
    private PoolCampMagic? campMagic;

    // The spells and effects of the party outside a fight.
    private PoolCampMagic Spells => campMagic ??= new PoolCampMagic(party, baseItems, random);

    // Script word $49E5 (POOLVARS.PAS:646, VarNoCasting): no magic works in this area.
    private bool NoCasting => scripts is not null && scripts.Memory[NoCastingAddress] > 0;

    private const ushort NoCastingAddress = 0x49E5;

    // OVL15.PAS:204-230, MayUseMagic: the current member's state.
    private string? MayUseMagic(string activity) =>
        party[current] is { Status: CreatureStatus.Okay } ? null : $"is in no condition to {activity}";

    /// <summary>The difficulty, 1 (Novice) to 5 (Champion).</summary>
    // DECIDED (user, 2026-12-27): a port addition from DKK (gameinit.pas:130 starts at 3).
    // DECIDED (user, 2026-12-29): it scales enemy hit points as in DKK (PoolScriptMachine).
    public byte Difficulty { get; private set; } = 3;

    /// <summary>The game speed, 0 (fastest) to 9 (slowest); a new game starts at 1 (OVL11.PAS:111).</summary>
    public byte GameSpeed { get; set; } = PoolGameSave.DefaultGameSpeed;

    /// <summary>The party is in camp.</summary>
    public bool Camping => camp is not null;

    // DECIDED (user, 2026-12-29): messages are paced as in DKK, the speed counting tenths of a second.
    // RES06.PAS:550, DelayByGameSpeed waits 225 milliseconds for each step of speed.
    private byte TextDelay => GameSpeed;

    // GameVars2 words 722 and 723: the steps between interruption rolls, and the chance (OVL20.PAS:80-81).
    private const ushort RestStepsAddress = 0x6DD2, RestChanceAddress = 0x6DD3;

    private bool campInterrupted;

    /// <summary>Whether the last camp was broken up, once: the area's script then has its say (OVL03.PAS:RunCamp).</summary>
    public bool TakeCampInterrupted()
    {
        var interrupted = campInterrupted;
        campInterrupted = false;
        return interrupted;
    }

    /// <summary>The party makes camp.</summary>
    public void Encamp(IndexedCanvas canvas, IPoolCampView view)
    {
        campView = view;
        resting ??= new PoolRestingParty(party, restTime, () => exploration.Clock,
            scripts is null
                ? null
                : () => (scripts.Memory[RestStepsAddress], scripts.Memory[RestChanceAddress]),
            random, minutes => Spells.PassMinutes(minutes));
        resting.Camp();
        PoolSpells.CancelStudy(party);
        camp = new CampScreens(text, new HorizontalMenuView(text, new HorizontalMenu()), roster, new CampState(this), new CampHost(this));
        current = Math.Clamp(current, 0, party.Count - 1);
        campView.DrawCamp(canvas, current);
        camp.Begin(canvas);
        Pump(canvas);
    }

    private void CampKey(IndexedCanvas canvas, char key, bool extended) =>
        Outcome(canvas, camp!.PressKey(canvas, key, extended));

    private void CampClick(IndexedCanvas canvas, int column, int row) =>
        Outcome(canvas, camp!.PressClick(canvas, column, row, new MenuClickContext { Interface = InterfaceState.Camping }));

    private void Outcome(IndexedCanvas canvas, CampScreenResult result)
    {
        switch (result)
        {
            case CampScreenResult.Save:
                camp!.OpenSaveSlots(canvas);
                break;
            case CampScreenResult.SaveSlot:
                var failure = SaveGame(camp!.SaveSlot);
                if (failure is not null)
                {
                    CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                    text.DisplayString(canvas, 1, 18, 10, 0, failure);
                }
                camp.OpenQuit(canvas);
                break;
            case CampScreenResult.View:
                view = new CharacterViewScreen(text, new ViewHost(this));
                view.Open(canvas);
                break;
            case CampScreenResult.Icon:
                StartIcon(canvas);
                break;
            case CampScreenResult.Exit or CampScreenResult.Interrupted:
                // OVL15.PAS:MakeCamp, leaving: the message and prompt lines are cleared by the area screen.
                PoolSpells.CancelStudy(party);
                camp = null;
                campInterrupted = result == CampScreenResult.Interrupted;
                break;
            case CampScreenResult.Quit:
                PoolSpells.CancelStudy(party);
                Exited = true;
                break;
        }
    }

    internal static IconLook Look(PoolCharacter character) =>
        new(character.IconHead, character.IconBody, character.IconSize, [.. character.IconColors]);

    internal static void Apply(PoolCharacter character, IconLook look)
    {
        character.IconHead = look.Head;
        character.IconBody = look.Body;
        character.IconSize = look.Size;
        for (var index = 0; index < character.IconColors.Length; index++)
        {
            character.IconColors[index] = look.Colors[index];
        }
    }

    // OVL15.PAS:855, AlterMenu's Icon: the editor on the current member, then the camp and its Alter menu again.
    private void StartIcon(IndexedCanvas canvas)
    {
        icons = new IconEditor(text, new HorizontalMenuView(text, new HorizontalMenu()), graphics.IconArt);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        icons.Begin(canvas, Look(party[current]));
    }

    private void IconKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (icons!.PressKey(canvas, key, extended) is { } look)
        {
            Chosen(canvas, look);
        }
    }

    private void IconClick(IndexedCanvas canvas, int column, int row)
    {
        if (icons!.PressClick(canvas, column, row, new MenuClickContext { Interface = InterfaceState.Camping }) is { } look)
        {
            Chosen(canvas, look);
        }
    }

    private void Chosen(IndexedCanvas canvas, IconLook look)
    {
        icons = null;
        Apply(party[current], look);
        campView!.DrawCamp(canvas, current);
        camp!.OpenAlter(canvas);
    }

    private string? SaveGame(char slot)
    {
        try
        {
            // A party still in its first party menu has no script state yet, and its setup plays when it is loaded.
            saves.Save(slot, new(
                exploration.Column, exploration.Row, exploration.Facing, exploration.Searching,
                exploration.Clock.Snapshot(), party, Difficulty, GameSpeed,
                Begun || resumed ? scripts?.Snapshot() : null,
                [.. Explored.MapIds.Select(id => new PoolExploredMap(id, Explored.Export(id), Explored.ExportDoors(id)))]));
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return "Could not save";
        }
    }

    private sealed class CampState(PoolOfRadianceFrontEnd end) : ICampPartyState
    {
        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CurrentIndex => end.current;

        public InterfaceState Interface => InterfaceState.Camping;

        // DECIDED (user, 2026-12-27): as in DKK, Up and Down choose a member and another key does nothing.
        // OVL19.PAS:1172-1204, UpdateSelectedCharacter, takes Home ('G') for the member before and End ('O') for the one
        // after, and any other key chooses the first.
        public void SelectAdjacent(byte key) => end.current = PartyOrder.Adjacent(end.party.Count, end.current, key);

        public void SelectMember(int index) => end.current = index;

        // OVL15.PAS:642-700.
        public void MoveCurrent(bool up) => end.current = up
            ? PartyOrder.MoveUp(end.party, end.current)
            : PartyOrder.MoveDown(end.party, end.current);

        public void RemoveCurrent() => end.RemoveMember();

        public byte Difficulty { get => end.Difficulty; set => end.Difficulty = value; }

        public byte TextDelay
        {
            get => end.GameSpeed;
            set => end.GameSpeed = value;
        }
    }

    private sealed class CampHost(PoolOfRadianceFrontEnd end, InterfaceState view = InterfaceState.Camping)
        : ICampScreensHost, IRestScreenHost, ICastScreenHost
    {
        private CastScreen? cast;
        private CampFixRules? fix;

        public IRestScreenHost RestHost => this;

        public void PrepareRest()
        {
        }

        public bool HasMember => end.current >= 0;

        public CastScreen CastScreen => cast ??= new CastScreen(end.text, end.roster, this);

        public ISpellPreparationHost NewPreparation() => new PreparationHost(end);

        public void DrawDisplayFrame(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public IReadOnlyList<(string Text, bool Heading)> EffectRows => PoolEffectList.Rows(end.party);

        public ICampRestTime Time => end.restTime;

        public byte TextDelay => end.TextDelay;

        public bool Remaining => !end.restTime.IsZero;

        // OVL15.PAS:314-325, RestParty: the longest study in the party.
        public void BeginPreparationRest()
        {
            end.resting!.FixRest = false;
            end.restTime.Clear();
            end.restTime.SetHoursAndMinutes(end.party.Max(
                member => SpellStorageRules.PreparationMinutes(member, spell => PoolSpells.Level(spell))));
            end.restProgress.Begin();
        }

        public bool BeginFix()
        {
            if (end.party.Count == 0)
            {
                return false;
            }
            var dice = new DiceRoller(end.random);
            fix = new CampFixRules([.. end.party.Select(member => new PoolFixMember(member))], end.restTime,
                (count, sides) => dice.Roll((byte)count, (byte)sides));
            // DECIDED (user, 2026-12-27): the Krynn games' Fix, which casts nothing where no magic works.
            return fix.Begin(end.NoCasting);
        }

        public void BeginFixRest()
        {
            end.resting!.FixRest = true;
            end.restProgress.Begin();
        }

        public IReadOnlyList<RestNotice> Step(out bool interrupted)
        {
            end.resting!.Notices.Clear();
            interrupted = end.restProgress.Step(end.resting, interactive: !end.resting.FixRest);
            return [.. end.resting.Notices];
        }

        public IReadOnlyList<RestNotice> FinishHealingRest() => fix!.FinishHealingRest();

        public IReadOnlyList<RestNotice> FinishCureRest() => fix!.FinishCureRest();

        // OVL15.PAS:314-330, RestParty: the rest time is cleared. Fix puts back the one it found.
        public void End(bool wasFix, bool interrupted)
        {
            end.resting!.FixRest = false;
            if (!wasFix)
            {
                end.restTime.Clear();
            }
        }

        public void DrawParty(IndexedCanvas canvas) =>
            end.roster.DisplayParty(canvas, end.party, end.current, InterfaceState.Camping, false);

        public void DrawPositionAndTime(IndexedCanvas canvas) => end.campView!.DrawLocation(canvas);

        public void PlaySound(ushort command)
        {
        }

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CasterIndex => end.current;

        public InterfaceState Interface => view;

        // OVL15.PAS:232-262, CastSpells.
        public string? Refusal() =>
            end.NoCasting ? "cannot cast spells in this area" : end.MayUseMagic("cast any spells");

        private readonly List<byte> listed = [];

        // The memorized spells by level, on the shared list.
        public IReadOnlyList<VerticalMenuRow>? List() => SpellRows(
            end.party[end.current].MemorizedSpells.Where(slot => slot.Spell != 0 && !slot.Pending).Select(slot => slot.Spell),
            listed);

        public void DrawListFrame(IndexedCanvas canvas) => DrawDisplayFrame(canvas);

        public ICastSpell Pick(int entry) => new Attempt(end, listed[entry]);

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            end.roster.DisplayParty(canvas, end.party, member < 0 ? end.current : member, view, false);
    }

    // The spells by level under their headings, those listed kept in the rows' order; null for none.
    internal static IReadOnlyList<VerticalMenuRow>? SpellRows(IEnumerable<byte> spells, List<byte> listed)
    {
        listed.Clear();
        List<VerticalMenuRow> rows = [];
        foreach (var line in SpellListLines.Grouped(spells, spell => spell, spell => (byte)PoolSpells.Level(spell)))
        {
            if (line.IsHeading)
            {
                rows.Add(new(SpellListLines.LevelLabels[line.Level], Heading: true));
                continue;
            }
            listed.Add(line.Entry);
            rows.Add(new(SpellListLines.SpellText(false, SpellNames.All[line.Entry], line.Count)));
        }
        return rows.Count == 0 ? null : rows;
    }

    // One chosen spell, cast by the current member: a memorized one, or an item's or scroll's.
    private sealed class Attempt(PoolOfRadianceFrontEnd end, byte spell, Item? item = null) : ICastSpell
    {
        public string Name => SpellNames.All[spell];

        // OVL22.PAS:459-512, ChooseSpellTargets outside a fight.
        public CastTargeting Targeting => PoolSpellTable.Row(spell).CampTarget switch
        {
            1 => CastTargeting.Caster,
            2 => CastTargeting.OneMember,
            4 => CastTargeting.Party,
            _ => CastTargeting.CombatOnly,
        };

        public bool AsksFlame => false;

        public bool Miscasts() => false;

        // PORT DEFECT: OVL22.PAS:533 says a combat-only spell "is a combat-only spell..."; the shared screen, "Can't be cast here...".
        public void Lose() => end.Spells.Lose(end.current, spell);

        public bool UseAnyway()
        {
            Spend();
            return true;
        }

        public CastOutcome Cast(IReadOnlyList<int> targets, int? flame)
        {
            var messages = end.Spells.Cast(end.current, spell, targets, fromItem: item is not null);
            Spend();
            return new(true, [.. messages.Select(line => ((IPartyMember)line.Who, line.Text))]);
        }

        private void Spend()
        {
            if (item is not null)
            {
                PoolItemUse.Spend(end.party[end.current], item, spell);
            }
        }
    }

    // OVL19.PAS:738-830, UseItem outside a fight, on the shared CastScreen: a scroll's spell is picked from its list.
    // PORT DEFECT: OVL19.PAS:765-780 shows "uses an item" and the item's line before an item's spell; the shared screen does not.
    private sealed class ItemCastHost(PoolOfRadianceFrontEnd end, Item item) : ICastScreenHost
    {
        private readonly List<byte> listed = [];

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CasterIndex => end.current;

        public byte TextDelay => end.TextDelay;

        public InterfaceState Interface => end.ViewingState;

        public string? Refusal() => null;

        public IReadOnlyList<VerticalMenuRow>? List() =>
            SpellRows(PoolItemUse.Spells(end.party[end.current], item, end.baseItems), listed);

        public void DrawListFrame(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public ICastSpell Pick(int entry) => new Attempt(end, listed[entry], item);

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            end.roster.DisplayParty(canvas, end.party, member < 0 ? end.current : member, Interface, false);
    }

    // Starts an item's or a scroll's cast from the item list.
    private void StartItemCast(IndexedCanvas canvas, Item item)
    {
        itemCast = new CastScreen(text, roster, new ItemCastHost(this, item));
        if (item.ScrollSpells is not null)
        {
            itemCast.OpenScroll(canvas);
        }
        else
        {
            itemCast.OpenSpell(canvas, new Attempt(this, PoolItemUse.Spell(item), item), fromItem: true);
        }
    }

    // OVL15.PAS:336-500, MemorizeSpells and ScribeScrolls, on the shared SpellPreparationScreen.
    // DECIDED (user, 2026-12-29): OVL22.PAS:301-445 lists every copy of a spell on its own line; the port counts them on one, as DKK
    // does, in the memorized and known lists.
    private sealed class PreparationHost(PoolOfRadianceFrontEnd end) : ISpellPreparationHost
    {
        private const byte LightGreen = 10;
        private readonly List<byte> entries = [];

        private PoolCharacter Current => end.party[end.current];

        public IPartyMember Member => Current;

        public byte TextDelay => end.TextDelay;

        public string? MemorizeRefusal() => end.MayUseMagic("memorize spells");

        public string? ScribeRefusal() => end.MayUseMagic("scribe any scrolls");

        public IReadOnlyList<VerticalMenuRow>? List(SpellPreparationList list)
        {
            var lines = list switch
            {
                SpellPreparationList.PendingMemorized => Grouped(Current.MemorizedSpells
                    .Where(slot => slot.Pending).Select(slot => (byte)(slot.Spell | 0x80))),
                SpellPreparationList.Known => Grouped(Enumerable.Range(1, PoolCharacter.SpellCount - 1)
                    .Where(spell => Current.KnownSpells[spell]).Select(spell => (byte)spell)),
                _ => SpellListLines.InOrder(
                    ScrollSpells(list == SpellPreparationList.PendingScribed), entry => Level(entry)),
            };
            entries.Clear();
            List<VerticalMenuRow> rows = [];
            foreach (var line in lines)
            {
                if (line.IsHeading)
                {
                    rows.Add(new(SpellListLines.LevelLabels[line.Level], Heading: true));
                    continue;
                }
                var spell = (byte)(line.Entry & 0x7F);
                entries.Add(spell);
                rows.Add(new(SpellListLines.SpellText(line.Entry > 0x7F, SpellNames.All[spell], line.Count)));
            }
            return rows.Count == 0 ? null : rows;
        }

        private static byte Level(byte entry) => (byte)PoolSpells.Level((byte)(entry & 0x7F));

        private static IReadOnlyList<SpellListLine<byte>> Grouped(IEnumerable<byte> spells) =>
            SpellListLines.Grouped(spells, spell => spell & 0x7F, Level);

        // The spells the member can learn from the scrolls they can read, with bit 7 for one being scribed.
        private IEnumerable<byte> ScrollSpells(bool pendingOnly)
        {
            foreach (var item in Current.Items)
            {
                if (item.ScrollSpells is null)
                {
                    continue;
                }
                if (!PoolItemUse.Reveal(Current, item, end.baseItems))
                {
                    continue;
                }
                foreach (var held in item.ScrollSpells)
                {
                    if (held.Spell is > 0 and <= PoolCharacter.SpellCount &&
                        (held.Pending || (!pendingOnly && PoolSpells.CanLearnFromScroll(Current, held.Spell))))
                    {
                        yield return (byte)(held.Spell | (held.Pending ? 0x80 : 0));
                    }
                }
            }
        }

        // OVL15.PAS:262-312, ShowSpellSlotsLeft.
        public bool DrawSlots(IndexedCanvas canvas, CanvasText text)
        {
            var member = Current;
            if (member.SpellSlots.All(slots => slots.All(count => count == 0)))
            {
                return false;
            }
            CanvasText.ClearRect(canvas, 1, 18, 38, 22);
            end.roster.DisplayCreatureName(canvas, member, 1, 19, false, InterfaceState.Camping);
            text.DisplayString(canvas, member.Name.Length + 2, 19, LightGreen, 0, "can memorize:");
            var row = 20;
            for (var spellClass = 0; spellClass < 2; spellClass++)
            {
                if (member.SpellSlots[spellClass].All(count => count == 0))
                {
                    continue;
                }
                text.DisplayString(canvas, 1, row, LightGreen, 0, spellClass == 0 ? "    Cleric Spells:" : "Magic-User Spells:");
                for (var level = 1; level <= PoolCharacter.SpellLevels; level++)
                {
                    if (member.SpellSlots[spellClass][level - 1] > 0)
                    {
                        text.DisplayString(canvas, 17 + (level * 3), row, LightGreen, 0,
                            PoolSpells.SlotsLeft(member, spellClass, level).ToString());
                    }
                }
                row++;
            }
            return true;
        }

        // The list to choose from leaves the free slots below it.
        public void DrawListFrame(IndexedCanvas canvas, bool memorize) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, memorize ? 16 : 22);

        public bool? Memorize(int entry) => PoolSpells.TryMemorize(Current, entries[entry]) ? false : null;

        public string? Scribe(int entry) => PoolSpells.TryScribe(Current, entries[entry]) switch
        {
            ScribeResult.AlreadyKnown => SpellStudyRules.AlreadyKnows,
            ScribeResult.AlreadyScribing => SpellStudyRules.AlreadyScribing,
            ScribeResult.CannotScribe => SpellStudyRules.CannotScribe,
            _ => null,
        };

        public void ResetMemorize() => SpellStorageRules.ResetMemorize(Current);

        public void ResetScribe() => SpellStorageRules.ResetScribe(Current);
    }
}
