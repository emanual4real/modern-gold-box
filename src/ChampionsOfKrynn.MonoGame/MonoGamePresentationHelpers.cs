using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.MainMenu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChampionsOfKrynn.MonoGame;

internal static class MonoGamePresentationHelpers
{
    /// <summary>
    /// saveload.pas, lines 656-657 and 791-792: ClearBottomLine, then the
    /// Loading or Saving notice in LightGreen from column 0 of row 24,
    /// over whatever the screen showed.
    /// </summary>
    public static void DrawPleaseWait(
        MonoGameTextScreen screen,
        PleaseWaitStep step)
    {
        if (step.Text is not { } text)
        {
            return;
        }
        BottomLine.Clear(screen);
        screen.Write(0, BottomLine.Row, PleaseWaitStep.TextColor, 0, text);
    }

    public static void DrawHorizontalOptions(
        MonoGameTextScreen screen,
        IReadOnlyList<string> options,
        int selection,
        int startColumn = 0)
    {
        var column = startColumn;
        for (var index = 0; index < options.Count; index++)
        {
            var text = options[index];
            // The source prompt row is 40 columns wide; an option may end
            // in the last column (e.g. the shop item menu, whose
            // "Ready Trade Drop Halve Join Sell Id Exit" is exactly 40).
            if (column + text.Length > 40)
            {
                break;
            }
            if (index == selection)
            {
                screen.Write(column, 24, 0, 15, text);
            }
            else
            {
                screen.Write(column, 24, 15, 0, text[..1]);
                if (text.Length > 1)
                {
                    screen.Write(
                        column + 1,
                        24,
                        10,
                        0,
                        text[1..]);
                }
            }
            column += text.Length + 1;
        }
    }

    public static Texture2D RenderPicture(
        GraphicsDevice device,
        DaxPicture picture,
        byte? transparentColor = null)
    {
        if (picture.Frames.Count == 0)
        {
            throw new InvalidDataException(
                "A DAX picture must contain a frame.");
        }
        var pixels = new Color[
            picture.PixelWidth *
            picture.Frames.Count *
            picture.Height];
        for (var frameIndex = 0;
             frameIndex < picture.Frames.Count;
             frameIndex++)
        {
            var frame = picture.Frames[frameIndex];
            for (var y = 0; y < picture.Height; y++)
            {
                for (var x = 0;
                     x < picture.PixelWidth;
                     x++)
                {
                    pixels[
                        y * picture.PixelWidth *
                            picture.Frames.Count +
                        frameIndex * picture.PixelWidth +
                        x] = frame[y * picture.PixelWidth + x] == transparentColor
                            ? Color.Transparent
                            : EgaPalette.Color(
                                frame[y * picture.PixelWidth + x]);
                }
            }
        }
        var texture = new Texture2D(
            device,
            picture.PixelWidth * picture.Frames.Count,
            picture.Height);
        texture.SetData(pixels);
        return texture;
    }

    public static string FormatArmorClass(Character character)
    {
        var armor = character.Runtime.FrontArmorClass ??
            character.Progression.BaseArmorClass;
        return armor < 0
            ? $"-{Math.Abs(armor)}"
            : armor.ToString();
    }

    public static void RecalculatePartyEquipment(
        Party party,
        BaseItemCatalog? baseItems)
    {
        if (baseItems is null)
        {
            return;
        }
        var equipment =
            new EquipmentRecalculationService(baseItems);
        foreach (var member in party.Members)
        {
            equipment.Recalculate(member);
        }
    }

    public static void DrawPartyRoster(
        MonoGameTextScreen screen,
        Party party,
        Character? highlighted,
        BaseItemCatalog? baseItems,
        int panelColumn)
    {
        RecalculatePartyEquipment(party, baseItems);
        highlighted ??= party.Current;
        screen.Write(panelColumn, 2, 15, 0, "Name");
        screen.Write(33, 2, 15, 0, "AC  HP");
        foreach (var (member, index) in
                 party.Members.Select(
                     (member, index) => (member, index)))
        {
            // charhlp.pas:DisplayParty, lines 549-552: the highlighted
            // member in white, the others through DisplayCreatureName
            // (lines 1008-1015): light red out of play, else light cyan
            // (the yellow enemy colour is for IN_COMBAT only).
            var active = ReferenceEquals(member, highlighted);
            var nameColor = active
                ? (byte)15
                : member.InPlay
                    ? (byte)11
                    : (byte)12;
            screen.Write(
                panelColumn,
                4 + index,
                nameColor,
                0,
                member.Identity.Name);
            // Lines 552-566: PrintArmorClass and PrintHitPoints at a
            // digit-band column, which ends the hit points in column 38
            // and the armor class in column 34.
            // PORT DEFECT: charhlp.pas:552-557 puts an AC of -100 or below
            // (acCur 160 and up) at column 32, ending in column 35; the
            // port ends every AC in column 34.
            var armorText = FormatArmorClass(member);
            screen.Write(
                35 - armorText.Length,
                4 + index,
                10,
                0,
                armorText);
            var hitPoints = member.CurrentHitPoints.ToString();
            screen.Write(
                39 - hitPoints.Length,
                4 + index,
                member.CurrentHitPoints <
                member.MaximumHitPoints
                    ? (byte)14
                    : (byte)10,
                0,
                hitPoints);
        }
    }

    public static string ResolveSaveDirectory(
        string? configuredDirectory) =>
        string.IsNullOrWhiteSpace(configuredDirectory)
            ? Path.Combine(Environment.CurrentDirectory, "saves")
            : Path.GetFullPath(configuredDirectory);
}
