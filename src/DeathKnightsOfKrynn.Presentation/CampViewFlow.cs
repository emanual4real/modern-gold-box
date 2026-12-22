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
    private static readonly string[] ClassNames =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Mage", "Thief", "Knight", "Cleric/Fighter", "Cleric/Fighter/Mage",
        "Cleric/Ranger", "Cleric/Mage", "Cleric/Thief", "Fighter/Mage", "Fighter/Thief", "Fighter/Mage/Thief", "Mage/Thief", "0 Level",
    ];

    private static readonly string[] RaceNames =
        ["Silvanesti Elf", "Qualinesti Elf", "Half-elf", "Mountain Dwarf", "Hill Dwarf", "Kender", "Human", "Monster"];

    private static readonly string[] AlignmentNames =
    [
        "Lawful Good", "Lawful Neutral", "Lawful Evil", "Neutral Good", "True Neutral", "Neutral Evil", "Chaotic Good",
        "Chaotic Neutral", "Chaotic Evil",
    ];

    private static readonly string[] DeityNames = ["None", "Paladine", "Majere", "Kiri-Jolith", "Mishakal", "Sirrion", "Reorx", "Shinare"];
    private static readonly string[] RobeNames = ["", "White", "Red", "Black"];
    private static readonly string[] GenderNames = ["Male", "Female"];
    private static readonly string[] MoneyNames = ["Silver", "Copper", "Bronze", "Platinum", "Steel", "Gems", "Jewelry"];
    private static readonly string[] StatusNames = ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];
    private static readonly string[] StatNames = ["STR ", "INT ", "WIS ", "DEX ", "CON ", "CHA "];

    private int viewChoice = 1;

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
        panel.DisplayCreatureName(canvas, c, 1, 1, false, state.Interface);
        text.DisplayString(canvas, 20, 1, White, 0, "Status:");
        text.DisplayString(canvas, 27, 1, LightGreen, 0, StatusNames[(int)c.Status]);
        text.DisplayString(canvas, 1, 3, White, 0, Name(GenderNames, c.Identity.Gender));
        text.DisplayString(canvas, 8, 3, White, 0, $"{c.Identity.Age} years");
        text.DisplayString(canvas, 1, 4, White, 0, Name(AlignmentNames, c.Identity.Alignment));
        text.DisplayString(canvas, 20, 4, White, 0, Name(RaceNames, (int)c.Identity.Race));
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
            heading += c.Identity.KnightOrder switch
            {
                1 => " of the Crown",
                2 => " of the Sword",
                3 => " of the Rose",
                _ => "",
            };
        }
        text.DisplayString(canvas, 1, 5, White, 0, heading);
        text.DisplayString(canvas, 1, 7, White, 0, "Level");
        var parts = levels.Where(level => level > 0).Select(level => ((byte)level).ToString()).ToList();
        text.DisplayString(canvas, 7, 7, White, 0, parts.Count == 0 ? "0" : string.Join('/', parts));
        text.DisplayString(canvas, 20, 7, White, 0, $"Experience {c.Progression.Experience}");
        for (var stat = 0; stat < 6; stat++)
        {
            text.DisplayString(canvas, 1, stat + 9, LightGreen, 0, StatNames[stat]);
            PrintStat(canvas, stat, false);
        }
        PrintMoney(canvas);
        PrintCombatStats(canvas);
        var slots = state.BaseItems is { } table ? EquippedSlots.Of(Sheet, table) : null;
        var detect = DetectMagic();
        if (slots?[0] is { } weapon)
        {
            text.DisplayString(canvas, 1, 21, LightGreen, 0, ItemNames.Build(weapon, false, detect));
        }
        if (slots?[2] is { } armor)
        {
            text.DisplayString(canvas, 1, 22, LightGreen, 0, ItemNames.Build(armor, false, detect));
        }
    }

    // charhlp.pas:477-483: some party member has Detect Magic (effect 5).
    private bool DetectMagic() => state.Party.Any(member => member.Effects.Any(effect => effect.Id == 5));

    private static string Name(string[] names, int index) => index >= 0 && index < names.Length ? names[index] : "";

    /// <summary>viewchar.pas:212-227 PrintMoney: steel, gems and jewelry (money types 4..6), right-aligned at column 38.</summary>
    private void PrintMoney(IndexedCanvas canvas)
    {
        var c = Sheet;
        DkkFrames.ClearBox(canvas, 20, 9, 38, 15);
        var row = 9;
        foreach (var (type, amount) in new[] { (4, c.Money.Steel), (5, c.Money.Gems), (6, c.Money.Jewelry) })
        {
            if (amount > 0)
            {
                text.DisplayString(canvas, 20, row, LightGreen, 0, MoneyNames[type]);
                var number = amount.ToString();
                text.DisplayString(canvas, 38 - number.Length, row, LightGreen, 0, number);
                row++;
            }
        }
    }

    /// <summary>viewchar.pas:229-283 PrintCombatStats, after charhlp.pas:RecalcStats.</summary>
    private void PrintCombatStats(IndexedCanvas canvas)
    {
        if (state.BaseItems is { } table)
        {
            var recalculated = CharacterStats.Recalculate(Sheet, table, state.PartyMoveModifier).Character;
            if (sheet is not null)
            {
                sheet = recalculated;
            }
            else
            {
                state.Current = recalculated;
            }
        }
        var c = Sheet;
        text.DisplayString(canvas, 20, 3, White, 0, "Hit Points ");
        DkkFrames.ClearBox(canvas, 31, 3, 37, 3);
        panel.PrintHitPoints(canvas, c, 31, 3, false, true);
        text.DisplayString(canvas, 1, 17, White, 0, "Armor Class");
        var stored = 60 - c.Combat.FrontArmorClass;
        var column = stored switch
        {
            >= 1 and <= 50 => 16,
            >= 51 and <= 60 => 17,
            >= 61 and <= 69 => 16,
            _ => 15,
        };
        DkkFrames.ClearBox(canvas, 15, 17, 17, 17);
        panel.PrintArmorClass(canvas, c, column, 17);
        text.DisplayString(canvas, 20, 17, White, 0, "Encumbrance");
        text.DisplayString(canvas, 33, 17, LightGreen, 0, CanvasText.RightAlign(c.Encumbrance.ToString(), 5));
        text.DisplayString(canvas, 1, 18, White, 0, "THAC0   ");
        text.DisplayString(canvas, 16, 18, LightGreen, 0, CanvasText.RightAlign((60 - c.Combat.AdjustedThac0).ToString(), 2));
        text.DisplayString(canvas, 20, 18, White, 0, "Movement");
        text.DisplayString(canvas, 35, 18, LightGreen, 0, CanvasText.RightAlign(c.Combat.CurrentMovement.ToString(), 3));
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
        text.DisplayString(canvas, 1, 19, White, 0, "Damage");
        text.DisplayString(canvas, 11, 19, LightGreen, 0, CanvasText.RightAlign(damage, 7));
    }

    /// <summary>viewchar.pas:285-313 PrintStat.</summary>
    private void PrintStat(IndexedCanvas canvas, int stat, bool modifying)
    {
        var c = Sheet;
        var color = modifying ? LightMagenta : LightGreen;
        var ability = c.Abilities[stat];
        DkkFrames.ClearBox(canvas, 5, stat + 9, 11, stat + 9);
        text.DisplayString(canvas, ability.Current < 10 ? 6 : 5, stat + 9, color, 0, ability.Current.ToString());
        if (stat == 0 && ability.Current == 18 && c.ExceptionalStrength > 0)
        {
            var s = c.ExceptionalStrength.ToString();
            if (c.ExceptionalStrength < 10)
            {
                s = "0" + s;
            }
            if (c.ExceptionalStrength == 100)
            {
                s = "00";
            }
            text.DisplayString(canvas, 7, 9, color, 0, $"({s})");
        }
        if (ability.Current != ability.Base || (stat == 0 && c.BaseExceptionalStrength != c.ExceptionalStrength))
        {
            text.DisplayString(canvas, 12, stat + 9, color, 0, "*");
        }
    }
}
