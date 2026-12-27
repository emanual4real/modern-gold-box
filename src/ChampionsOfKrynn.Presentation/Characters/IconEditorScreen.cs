using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>
/// The shared <see cref="IconEditor"/> for CoK's two hosts, the party menu and camp: it opens the editor on the character a screen
/// names, keeps it until that screen moves on, and hands back what the player settled on.
/// </summary>
public sealed class IconEditorScreen(CanvasText text, IIconEditorArt art)
{
    private readonly IconEditor editor = new(
        text,
        new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 },
        art);
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private Character? target;

    /// <summary>Opens the editor when <paramref name="character"/> is new to it; null closes it.</summary>
    public void Sync(IndexedCanvas canvas, Character? character)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (ReferenceEquals(character, target))
        {
            return;
        }
        target = character;
        if (character is null)
        {
            editor.Close();
            return;
        }
        // The inside of the window frame, and the bottom line.
        CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        var appearance = character.Appearance;
        editor.Begin(canvas, new IconLook(appearance.IconHead, appearance.IconBody, appearance.IconSize, [.. appearance.IconColors]));
    }

    public IconLook? PressKey(IndexedCanvas canvas, char key, bool extended) => Settle(editor.PressKey(canvas, key, extended));

    public IconLook? PressClick(IndexedCanvas canvas, int column, int row) => Settle(editor.PressClick(canvas, column, row, context));

    /// <summary>Puts the editor's answer on the character.</summary>
    public static void Apply(Character character, IconLook look)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(look);
        character.Appearance.IconHead = look.Head;
        character.Appearance.IconBody = look.Body;
        character.Appearance.IconSize = look.Size;
        for (var index = 0; index < look.Colors.Count; index++)
        {
            character.Appearance.SetIconColor(index, look.Colors[index]);
        }
    }

    private IconLook? Settle(IconLook? look)
    {
        if (look is not null)
        {
            target = null;
        }
        return look;
    }
}
