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
    public const string ViewWords = "Items Spells Trade Deposit Drop Heal Cure Exit";

    private const byte LightMagenta = 13;

    // gdconsts.pas:408-434 (DKK).
    private static readonly string[] ClassNames = CharacterCreation.ClassNames;

    private static readonly string[] RaceNames = CharacterCreation.RaceNames;

    private static readonly string[] AlignmentNames = CharacterCreation.AlignmentNames;

    private static readonly string[] DeityNames = [.. DeityRules.Names];
    private static readonly string[] RobeNames = [.. Krynn.Core.Moons.RobeRules.Names];
    private static readonly string[] GenderNames = CharacterCreation.GenderNames;
    private static readonly string[] MoneyNames = ["Silver", "Copper", "Bronze", "Platinum", "Steel", "Gems", "Jewelry"];
    private static readonly string[] StatusNames = ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];
    private static readonly string[] StatNames = ["STR ", "INT ", "WIS ", "DEX ", "CON ", "CHA "];

    private int viewChoice = 1;

    private readonly CharacterSheetPanel sheetPanel = new(text, panel);

    /// <summary>viewchar.pas:315-396 ViewCharMenu, up to the choice: the sheet, then the words that apply.</summary>
    private void StartView(IndexedCanvas canvas)
    {
        viewChoice = 1;
        tradeIndex = Math.Max(state.CurrentIndex, 0);
        OpenView(canvas);
    }

    private void OpenView(IndexedCanvas canvas)
    {
        if (state.Current is not { } character)
        {
            Reopen(canvas);
            return;
        }
        mode = Mode.View;
        DisplayChar(canvas);
        character = state.Current ?? character;
        var hasSpells = character.Spells is { } block && block.Memorized.Count > 0;
        var hasMoney = character.Money.Steel > 0 || character.Money.Gems > 0 || character.Money.Jewelry > 0;
        byte count = 0;
        var table = menu.Menu;
        Array.Fill(table.Ordinals, (byte)255);
        if (character.Items.Count > 0)
        {
            table.AppendChoice(0, ref count);
        }
        if (hasSpells)
        {
            table.AppendChoice(1, ref count);
        }
        // viewchar.pas:344-348: Trade needs a player character (or one not enabled, or animated) with money, and not in combat.
        if ((character.Identity.Npc < NonPlayer || !character.Enabled || character.Status == CreatureStatus.Animated) && hasMoney
            && state.Interface != InterfaceState.InCombat)
        {
            table.AppendChoice(2, ref count);
        }
        if (hasMoney)
        {
            // Deposit is the vault's word, Drop everyone else's (viewchar.pas:354-359).
            table.AppendChoice(state.Interface == InterfaceState.InVault ? (byte)3 : (byte)4, ref count);
        }
        if (PaladinAbilities.CanHeal(character, false))
        {
            table.AppendChoice(5, ref count);
        }
        if (PaladinAbilities.CanCure(character, false))
        {
            table.AppendChoice(6, ref count);
        }
        table.AppendChoice(7, ref count);
        table.SelectedChoice = viewChoice;
        menu.Open(canvas, "", ViewWords);
    }

    private const int NonPlayer = 2;

    private void ViewAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        viewChoice = menu.Menu.SelectedChoice;
        if (extended)
        {
            if (answer != Escape)
            {
                OpenView(canvas);
                return;
            }
            answer = 7;
        }
        if (answer == 7 && viewOnly)
        {
            // The combat menu's View: back to the combat screen, which the host draws.
            viewOnly = false;
            IsOpen = false;
            ViewClosed?.Invoke();
            return;
        }
        if (answer == 7)
        {
            // viewchar.pas:393-395: the interface is drawn again.
            RedrawRequested = true;
            afterRedraw = Reopen;
            mode = Mode.Pause;
            return;
        }
        if (answer == 0)
        {
            StartItems(canvas);
            return;
        }
        if (answer == 1)
        {
            // viewchar.pas:381: SpellMenu(0, 0, index, hasSpells), the memorized spells to look at; the sheet is drawn again after.
            flowEnd = OpenView;
            StartFlow(canvas, ViewSpellsFlow(canvas));
            return;
        }
        if (answer == 2)
        {
            flowEnd = OpenView;
            StartFlow(canvas, TradeMoneyFlow(canvas));
            return;
        }
        if (answer is 3 or 4)
        {
            flowEnd = OpenView;
            StartFlow(canvas, DropMoneyFlow(canvas));
            return;
        }
        flowEnd = OpenView;
        StartFlow(canvas, answer == 5 ? LayOnHandsFlow(canvas) : CureDiseaseFlow(canvas));
    }

    // viewchar.pas:1200-1220 PaladinLayOnHands: the interface is drawn, a member chosen, healed twice the paladin's level, and the sheet
    // comes back.
    private IEnumerable<bool> LayOnHandsFlow(IndexedCanvas canvas)
    {
        RedrawRequested = true;
        afterRedraw = c => Resume(c);
        mode = Mode.Pause;
        yield return true;
        targetQuery = "Heal whom?";
        foreach (var step in ChooseMemberFlow(canvas, 0))
        {
            yield return step;
        }
        if (chosenMember < 0)
        {
            yield break;
        }
        BeginWork(canvas);
        var caster = work!;
        var paladin = caster.Creatures[Math.Max(state.CurrentIndex, 0)];
        var target = caster.Creatures[chosenMember];
        var name = target.Character.Identity.Name;
        var healed = PaladinAbilities.LayOnHands(caster.Engine, paladin, target);
        caster.Commit();
        BeginBottomLine(canvas, name + (healed ? " feels better" : " is unaffected"));
        yield return true;
    }

    // viewchar.pas:1222-1234 PaladinCureDisease: asks whom, then does nothing.
    // SOURCE DEFECT: viewchar.pas:1229-1233 the answer is not used (the else branch is empty), so no one is cured and no use is spent; kept.
    private IEnumerable<bool> CureDiseaseFlow(IndexedCanvas canvas)
    {
        RedrawRequested = true;
        afterRedraw = c => Resume(c);
        mode = Mode.Pause;
        yield return true;
        targetQuery = "Cure whom?";
        foreach (var step in ChooseMemberFlow(canvas, 0))
        {
            yield return step;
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
        var slots = state.BaseItems is { } table ? EquippedSlots.Of(Sheet, table) : null;
        var detect = DetectMagic();
        // The combat numbers are worked out first (charhlp.pas:RecalcStats, PrintCombatStats 229-283).
        RecalculateForSheet();
        c = Sheet;
        sheetPanel.Draw(canvas, SheetView(c, heading, parts, slots, detect), state.Interface);
    }

    private CharacterSheetContents SheetView(DeathKnightsCharacter c, string heading, List<string> parts, EquippedSlots? slots, bool detect)
    {
        var attack = c.Combat.Current[0];
        var damage = $"{attack.Rolls}d{attack.Dice}";
        if (attack.Modifier > 0)
        {
            damage += $"+{attack.Modifier}";
        }
        if (attack.Modifier < 0)
        {
            damage += $"-{-attack.Modifier}";
        }
        return new CharacterSheetContents
        {
            Member = c,
            Status = StatusNames[(int)c.Status],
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
            Damage = damage,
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
            exceptional = c.ExceptionalStrength == 100 ? "00" : c.ExceptionalStrength < 10 ? "0" + c.ExceptionalStrength : c.ExceptionalStrength.ToString();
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
