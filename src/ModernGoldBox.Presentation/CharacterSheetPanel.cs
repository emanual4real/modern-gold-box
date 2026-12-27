using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>One ability on the sheet (viewchar.pas:PrintStat 285-313, CoK 292-319).</summary>
/// <param name="Name">The row's label, such as "STR ".</param>
/// <param name="Current">The score now.</param>
/// <param name="ExceptionalText">The text in brackets after an 18 (such as "00" or "75"), or null for none.</param>
/// <param name="Changed">The score differs from its base: a star follows it.</param>
public sealed record SheetAbility(string Name, int Current, string? ExceptionalText, bool Changed);

/// <summary>One kind of coin on the sheet's money box.</summary>
public sealed record SheetMoney(string Name, long Amount);

/// <summary>
/// What a game tells the shared sheet about a character. The game works out every text (the class line with its deity, robe and Knight
/// order; the levels; the damage) because the rules differ between games; the panel only places them.
/// </summary>
public sealed class CharacterSheetContents
{
    public required IPartyMember Member { get; init; }
    public required string Status { get; init; }
    public required string Gender { get; init; }
    public required int Age { get; init; }
    public required string Alignment { get; init; }
    public required string Race { get; init; }

    /// <summary>The line on row 5: the class with its deity, robe order and Knight order.</summary>
    public required string ClassLine { get; init; }

    /// <summary>The levels, joined by slashes.</summary>
    public required string Levels { get; init; }

    public required long Experience { get; init; }
    public required IReadOnlyList<SheetAbility> Abilities { get; init; }

    /// <summary>The coins the character has; only those above zero are listed.</summary>
    public required IReadOnlyList<SheetMoney> Money { get; init; }

    public required int Encumbrance { get; init; }

    /// <summary>The number the sheet shows after THAC0 (60 minus the adjusted value).</summary>
    public required int Thac0 { get; init; }

    public required int Movement { get; init; }

    /// <summary>The weapon's damage, such as "1d8+2".</summary>
    public required string Damage { get; init; }

    /// <summary>The names of the weapon and the armor the character wears, or null.</summary>
    public string? Weapon { get; init; }

    public string? Armor { get; init; }
}

/// <summary>
/// The character sheet's contents (viewchar.pas:DisplayChar, PrintMoney, PrintCombatStats and PrintStat; CoK 137-319, DKK 129-313): the
/// layout, over a <see cref="CharacterSheetContents"/>. The frame around it belongs to the game.
/// </summary>
// DECIDED (user, 2026-12-24): one layout for both games, from DKK's code. CoK's dual-class levels are not shown (dual class was never
// finished in CoK: compare/viewchar.md VC-13).
public sealed class CharacterSheetPanel(CanvasText text, PartyRosterPanel panel)
{
    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;
    private const byte White = 15;

    /// <summary>The sheet's contents, without the frame. <paramref name="drawMoney"/> false leaves the money box to a menu drawn in it.</summary>
    public void Draw(IndexedCanvas canvas, CharacterSheetContents view, InterfaceState state, bool drawMoney = true)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(view);
        panel.DisplayCreatureName(canvas, view.Member, 1, 1, false, state);
        text.DisplayString(canvas, 20, 1, White, 0, "Status:");
        text.DisplayString(canvas, 27, 1, LightGreen, 0, view.Status);
        text.DisplayString(canvas, 1, 3, White, 0, view.Gender);
        text.DisplayString(canvas, 8, 3, White, 0, $"{view.Age} years");
        text.DisplayString(canvas, 1, 4, White, 0, view.Alignment);
        text.DisplayString(canvas, 20, 4, White, 0, view.Race);
        text.DisplayString(canvas, 1, 5, White, 0, view.ClassLine);
        text.DisplayString(canvas, 1, 7, White, 0, "Level");
        text.DisplayString(canvas, 7, 7, White, 0, view.Levels);
        text.DisplayString(canvas, 20, 7, White, 0, $"Experience {view.Experience}");
        for (var stat = 0; stat < view.Abilities.Count; stat++)
        {
            text.DisplayString(canvas, 1, stat + 9, LightGreen, 0, view.Abilities[stat].Name);
            PrintStat(canvas, view, stat, false);
        }
        if (drawMoney)
        {
            PrintMoney(canvas, view);
        }
        PrintCombatStats(canvas, view);
        if (view.Weapon is { } weapon)
        {
            text.DisplayString(canvas, 1, 21, LightGreen, 0, weapon);
        }
        if (view.Armor is { } armor)
        {
            text.DisplayString(canvas, 1, 22, LightGreen, 0, armor);
        }
    }

    /// <summary>viewchar.pas:PrintMoney (DKK 212-227): the coins the character has, from row 9 of the box at column 20.</summary>
    public void PrintMoney(IndexedCanvas canvas, CharacterSheetContents view)
    {
        CanvasText.ClearRect(canvas, 20, 9, 38, 15);
        var row = 9;
        foreach (var coin in view.Money.Where(coin => coin.Amount > 0))
        {
            text.DisplayString(canvas, 20, row, LightGreen, 0, coin.Name);
            var number = coin.Amount.ToString();
            text.DisplayString(canvas, 38 - number.Length, row, LightGreen, 0, number);
            row++;
        }
    }

    /// <summary>viewchar.pas:PrintCombatStats (DKK 229-283).</summary>
    public void PrintCombatStats(IndexedCanvas canvas, CharacterSheetContents view)
    {
        text.DisplayString(canvas, 20, 3, White, 0, "Hit Points ");
        CanvasText.ClearRect(canvas, 31, 3, 37, 3);
        panel.PrintHitPoints(canvas, view.Member, 31, 3, false, true);
        text.DisplayString(canvas, 1, 17, White, 0, "Armor Class");
        var stored = 60 - view.Member.ArmorClass;
        var column = stored switch
        {
            >= 1 and <= 50 => 16,
            >= 51 and <= 60 => 17,
            >= 61 and <= 69 => 16,
            _ => 15,
        };
        CanvasText.ClearRect(canvas, 15, 17, 17, 17);
        panel.PrintArmorClass(canvas, view.Member, column, 17);
        text.DisplayString(canvas, 20, 17, White, 0, "Encumbrance");
        text.DisplayString(canvas, 33, 17, LightGreen, 0, CanvasText.RightAlign(view.Encumbrance.ToString(), 5));
        text.DisplayString(canvas, 1, 18, White, 0, "THAC0   ");
        text.DisplayString(canvas, 16, 18, LightGreen, 0, CanvasText.RightAlign(view.Thac0.ToString(), 2));
        text.DisplayString(canvas, 20, 18, White, 0, "Movement");
        text.DisplayString(canvas, 35, 18, LightGreen, 0, CanvasText.RightAlign(view.Movement.ToString(), 3));
        text.DisplayString(canvas, 1, 19, White, 0, "Damage");
        text.DisplayString(canvas, 11, 19, LightGreen, 0, CanvasText.RightAlign(view.Damage, 7));
    }

    /// <summary>viewchar.pas:PrintStat (DKK 285-313): the score, the bracketed exceptional strength and the star for a changed one.</summary>
    public void PrintStat(IndexedCanvas canvas, CharacterSheetContents view, int stat, bool modifying)
    {
        var color = modifying ? LightMagenta : LightGreen;
        var ability = view.Abilities[stat];
        CanvasText.ClearRect(canvas, 5, stat + 9, 11, stat + 9);
        text.DisplayString(canvas, ability.Current < 10 ? 6 : 5, stat + 9, color, 0, ability.Current.ToString());
        if (ability.ExceptionalText is { } exceptional)
        {
            text.DisplayString(canvas, 7, stat + 9, color, 0, $"({exceptional})");
        }
        if (ability.Changed)
        {
            text.DisplayString(canvas, 12, stat + 9, color, 0, "*");
        }
    }
}
