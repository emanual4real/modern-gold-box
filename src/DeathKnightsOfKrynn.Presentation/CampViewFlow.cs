using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;
using Krynn.Core.Characters;
using Krynn.Core.Knights;
using Krynn.Core.Deities;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

public sealed partial class CampMenu
{
    private const byte LightMagenta = 13;

    // gdconsts.pas:408-434 (DKK).
    private static readonly string[] ClassNames = CharacterCreation.ClassNames;

    private static readonly string[] RaceNames = CharacterCreation.RaceNames;

    private static readonly string[] AlignmentNames = CharacterCreation.AlignmentNames;

    private static readonly string[] DeityNames = [.. DeityRules.Names];
    private static readonly string[] RobeNames = [.. Krynn.Core.Moons.RobeRules.Names];
    private static readonly string[] GenderNames = CharacterCreation.GenderNames;
    private static readonly string[] MoneyNames = ["Silver", "Copper", "Bronze", "Platinum", "Steel", "Gems", "Jewelry"];
    private static readonly string[] StatNames = ["STR ", "INT ", "WIS ", "DEX ", "CON ", "CHA "];

    private CharacterViewScreen? viewScreen;
    private CharacterViewScreen ViewScreen => viewScreen ??= new CharacterViewScreen(text, new ViewHost(this));
    // Where the screen goes when it closes, when it is not the whole sheet (the town menus' money list).
    private Action<IndexedCanvas>? viewEnd;
    private int tradeIndex;

    private readonly CharacterSheetPanel sheetPanel = new(text, panel);

    /// <summary>viewchar.pas:315-396 ViewCharMenu on the shared <see cref="CharacterViewScreen"/>.</summary>
    private void StartView(IndexedCanvas canvas)
    {
        if (state.Current is null)
        {
            Reopen(canvas);
            return;
        }
        tradeIndex = Math.Max(state.CurrentIndex, 0);
        viewEnd = null;
        mode = Mode.View;
        ViewScreen.Open(canvas);
        ViewAnswered(canvas);
    }

    // The town menus' Drop (or Deposit) of money, then <paramref name="after"/>.
    private void StartDropMoney(IndexedCanvas canvas, Action<IndexedCanvas> after, bool onSheet = true)
    {
        viewEnd = after;
        mode = Mode.View;
        ViewScreen.OpenDropMoney(canvas, onSheet);
        ViewAnswered(canvas);
    }

    private void ViewContinue(IndexedCanvas canvas)
    {
        mode = Mode.View;
        ViewScreen.Continue(canvas);
        ViewAnswered(canvas);
    }

    // After a key, a click, time or a request done: what the sheet asks for.
    private void ViewAnswered(IndexedCanvas canvas)
    {
        switch (ViewScreen.Request)
        {
            case CharacterViewRequest.Redraw:
                RedrawRequested = true;
                afterRedraw = ViewContinue;
                mode = Mode.Pause;
                break;
            case CharacterViewRequest.Items:
                StartItems(canvas);
                break;
            case CharacterViewRequest.Spells:
                // viewchar.pas:381: SpellMenu(0, 0, index, hasSpells), the memorized spells to look at.
                flowEnd = ViewContinue;
                StartFlow(canvas, ViewSpellsFlow(canvas));
                break;
            case CharacterViewRequest.Closed when viewEnd is { } after:
                viewEnd = null;
                after(canvas);
                break;
            case CharacterViewRequest.Closed when viewOnly:
                // The combat menu's View: back to the combat screen, which the host draws.
                viewOnly = false;
                IsOpen = false;
                ViewClosed?.Invoke();
                break;
            case CharacterViewRequest.Closed:
                // viewchar.pas:393-395: the interface is drawn again.
                RedrawRequested = true;
                afterRedraw = Reopen;
                mode = Mode.Pause;
                break;
        }
    }

    private const int NonPlayer = 2;

    private sealed class ViewHost(CampMenu owner) : ICharacterViewHost
    {
        private ICampState State => owner.St;
        private DeathKnightsCharacter Current => State.Current!;

        public IReadOnlyList<IPartyMember> Party => State.Party;
        public int CurrentIndex => State.Current is null ? -1 : State.CurrentIndex;
        public InterfaceState Interface => State.Interface;
        public byte TextDelay => State.TextDelay;

        // viewchar.pas:344-359: Trade needs a player character (or one not enabled, or animated), and not in combat.
        public ViewCharacterOffer Offer
        {
            get
            {
                var character = Current;
                return new ViewCharacterOffer(
                    HasItems: character.Items.Count > 0,
                    // DECIDED (user, 2026-12-27): DKK viewchar.pas:341-345 also offer Spells when every memorized spell still waits on a
                    // rest; choosing it lists nothing. The port leaves the word out then (see CharacterRules.HasReadySpell).
                    HasSpells: CharacterRules.HasReadySpell(character),
                    HasMoney: HasCoins(character),
                    MayTrade: (character.Identity.Npc < NonPlayer || !character.Enabled || character.Status == CreatureStatus.Animated)
                        && Interface != InterfaceState.InCombat,
                    InVault: Interface == InterfaceState.InVault,
                    CanHeal: PaladinAbilities.CanHeal(character, false),
                    CanCure: PaladinAbilities.CanCure(character, false));
            }
        }

        public void DrawSheet(IndexedCanvas canvas) => owner.DisplayChar(canvas);
        public void DrawMoney(IndexedCanvas canvas) => owner.PrintMoney(canvas);

        // Steel first: the source builds the list from jewelry back, each new row ahead.
        private List<(int Type, long Amount)> Held()
        {
            var money = Current.Money;
            return new[] { (0, (long)money.Steel), (1, (long)money.Gems), (2, (long)money.Jewelry) }.Where(coin => coin.Item2 > 0).ToList();
        }

        public IReadOnlyList<SheetMoney> Coins => Held().Select(coin => new SheetMoney(MoneyNames[4 + coin.Type], coin.Amount)).ToArray();

        // money.pas:DropMoney: in the vault the coins go into the pool; elsewhere they are lost.
        public void DropCoins(int coin, ushort amount)
        {
            var type = Held()[coin].Type;
            var character = Current;
            var vault = Interface == InterfaceState.InVault;
            var pool = new MoneyPool();
            (pool.Coins[MoneyRules.Steel], pool.Coins[MoneyRules.Gems], pool.Coins[MoneyRules.Jewelry]) = State.PooledMoney;
            MoneyRules.DropMoney(character, pool, amount, type, vault);
            State.Current = character;
            if (vault)
            {
                State.PooledMoney =
                    ((int)pool.Coins[MoneyRules.Steel], (int)pool.Coins[MoneyRules.Gems], (int)pool.Coins[MoneyRules.Jewelry]);
            }
        }

        public bool TradeCoins(int coin, int member, ushort amount)
        {
            var giver = Current;
            var receiver = State.Party[member];
            if (!MoneyRules.TradeMoney(giver, receiver, amount, Held()[coin].Type))
            {
                return false;
            }
            State.Current = giver;
            State.ReplaceMember(member, receiver);
            return true;
        }

        public int TradeTarget { get => owner.tradeIndex; set => owner.tradeIndex = value; }

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            owner.Pnl.DisplayParty(canvas, State.Party, member, Interface, false);

        // viewchar.pas:1200-1220 PaladinLayOnHands: the member is healed twice the paladin's level.
        public string CureDisease(int member)
        {
            owner.BeginWork();
            var caster = owner.work!;
            var paladin = caster.Creatures[Math.Max(State.CurrentIndex, 0)];
            var target = caster.Creatures[member];
            var name = target.Character.Identity.Name;
            var cured = PaladinAbilities.CureDisease(caster.Engine, paladin, target);
            caster.Commit();
            return name + (cured ? " is cured" : " is unaffected");
        }

        public string LayOnHands(int member)
        {
            owner.BeginWork();
            var caster = owner.work!;
            var paladin = caster.Creatures[Math.Max(State.CurrentIndex, 0)];
            var target = caster.Creatures[member];
            var name = target.Character.Identity.Name;
            var healed = PaladinAbilities.LayOnHands(caster.Engine, paladin, target);
            caster.Commit();
            return name + (healed ? " feels better" : " is unaffected");
        }
    }

    private IEnumerable<bool> ViewSpellsFlow(IndexedCanvas canvas)
    {
        spellIndex = -1;
        if (BeginSpellMenu(canvas, Core.Magic.SpellRules.ListMode.Memorized, 0))
        {
            yield return true;
        }
    }

    // The character the sheet shows: the one being made while the creation screens run, else the current member.
    private DeathKnightsCharacter? sheet;

    private DeathKnightsCharacter Sheet => sheet ?? state.Current!;

    /// <summary>viewchar.pas:129-210 DisplayChar.</summary>
    private void DisplayChar(IndexedCanvas canvas)
    {
        var c = Sheet;
        frames.DrawCharSheetFrame(canvas, state.MoonPhases);
        var levels = c.Progression.ClassLevels;
        var heading = Name(ClassNames, (int)c.Identity.CharacterClass);
        if (levels[0] > 0)
        {
            heading = $"{Name(DeityNames, c.Identity.Deity)} {heading}";
        }
        if (levels[5] > 0)
        {
            // viewchar.pas:158-162 inserts the robe before the word "Mage" (the first M with a g two letters on).
            // When no "M?g" is found the source's index runs past the end and the robe is appended.
            var at = 0;
            while (at < heading.Length && !(heading[at] == 'M' && at + 2 < heading.Length && heading[at + 2] == 'g'))
            {
                at++;
            }
            heading = heading.Insert(at, Name(RobeNames, c.Identity.RobeOrder) + " ");
        }
        if (levels[7] > 0)
        {
            heading += KnightRules.Title(c.Identity.KnightOrder);
        }
        var parts = levels.Where(level => level > 0).Select(level => ((byte)level).ToString()).ToList();
        var slots = state.BaseItems is { } table ? DeathKnightsSlots.Of(Sheet, table) : null;
        var detect = DetectMagic();
        // The combat numbers are worked out first (charhlp.pas:RecalcStats, PrintCombatStats 229-283).
        RecalculateForSheet();
        c = Sheet;
        sheetPanel.Draw(canvas, SheetView(c, heading, parts, slots, detect), state.Interface);
    }

    private CharacterSheetContents SheetView(DeathKnightsCharacter c, string heading, List<string> parts, EquippedSlots? slots, bool detect)
    {
        var attack = c.Combat.Current[0];
        return new CharacterSheetContents
        {
            Member = c,
            Status = CharacterWords.Statuses[(int)c.Status],
            Gender = Name(GenderNames, c.Identity.Gender),
            Age = c.Identity.Age,
            Alignment = Name(AlignmentNames, c.Identity.Alignment),
            Race = Name(RaceNames, (int)c.Identity.Race),
            ClassLine = heading,
            Levels = parts.Count == 0 ? "0" : string.Join('/', parts),
            Experience = c.Progression.Experience,
            Abilities = Enumerable.Range(0, 6).Select(stat => SheetAbilityOf(c, stat)).ToArray(),
            Money = [new SheetMoney(MoneyNames[4], c.Money.Steel), new SheetMoney(MoneyNames[5], c.Money.Gems), new SheetMoney(MoneyNames[6], c.Money.Jewelry)],
            Encumbrance = c.Encumbrance,
            Thac0 = 60 - c.Combat.AdjustedThac0,
            Movement = c.Combat.CurrentMovement,
            Damage = CharacterWords.Damage(attack.Rolls, attack.Dice, attack.Modifier),
            Weapon = slots?[0] is { } weapon ? ItemNames.Build(weapon, false, detect) : null,
            Armor = slots?[2] is { } armor ? ItemNames.Build(armor, false, detect) : null,
        };
    }

    private static SheetAbility SheetAbilityOf(DeathKnightsCharacter c, int stat)
    {
        var ability = c.Abilities[stat];
        string? exceptional = null;
        if (stat == 0 && ability.Current == 18 && c.ExceptionalStrength > 0)
        {
            exceptional = CharacterWords.ExceptionalStrength(c.ExceptionalStrength);
        }
        var changed = ability.Current != ability.Base || (stat == 0 && c.BaseExceptionalStrength != c.ExceptionalStrength);
        return new SheetAbility(StatNames[stat], ability.Current, exceptional, changed);
    }

    private void RecalculateForSheet()
    {
        if (state.BaseItems is { } table)
        {
            CharacterStats.Recalculate(Sheet, table, state.PartyMoveModifier);
            var recalculated = Sheet;
            if (sheet is not null)
            {
                sheet = recalculated;
            }
            else
            {
                state.Current = recalculated;
            }
        }
    }

    // charhlp.pas:477-483: some party member has Detect Magic (effect 5).
    private bool DetectMagic() => state.Party.Any(member => member.Effects.Any(effect => effect.Id == 5));

    private static string Name(string[] names, int index) => index >= 0 && index < names.Length ? names[index] : "";

    private void PrintStat(IndexedCanvas canvas, int stat, bool modifying) =>
        sheetPanel.PrintStat(canvas, SheetView(Sheet, "", [], null, false), stat, modifying);

    /// <summary>viewchar.pas:229-283 PrintCombatStats, after charhlp.pas:RecalcStats.</summary>
    private void PrintCombatStats(IndexedCanvas canvas)
    {
        RecalculateForSheet();
        sheetPanel.PrintCombatStats(canvas, SheetView(Sheet, "", [], null, false));
    }

    private void PrintMoney(IndexedCanvas canvas) => sheetPanel.PrintMoney(canvas, SheetView(Sheet, "", [], null, false));
}
