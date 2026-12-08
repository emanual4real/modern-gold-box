using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class CharacterAppearanceSession
{
    private readonly byte originalHead;
    private readonly byte originalBody;
    private readonly byte originalSize;
    private readonly byte[] originalColors;
    private byte editHead;
    private byte editBody;
    private byte editSize;
    private byte[] editColors;
    private int colorSlot;
    private int colorLayer;
    private bool editingHead;

    public CharacterAppearanceSession(Character character)
    {
        Character = character ??
            throw new ArgumentNullException(nameof(character));
        originalHead = character.Appearance.IconHead;
        originalBody = character.Appearance.IconBody;
        originalSize = character.Appearance.IconSize;
        originalColors = character.Appearance.IconColors.ToArray();
        editHead = originalHead;
        editBody = originalBody;
        editSize = originalSize;
        editColors = originalColors.ToArray();
        Mode = CharacterAppearanceMode.Main;
    }

    public Character Character { get; }
    public CharacterAppearanceMode Mode { get; private set; }
    public int Selection { get; private set; }
    public bool Completed { get; private set; }
    public byte OriginalHead => originalHead;
    public byte OriginalBody => originalBody;
    public byte OriginalSize => originalSize;
    public IReadOnlyList<byte> OriginalColors => originalColors;

    public IReadOnlyList<string> Options => Mode switch
    {
        CharacterAppearanceMode.Main =>
        [
            "Parts",
            "1st-color",
            "2nd-color",
            "Size",
            "Exit",
        ],
        CharacterAppearanceMode.Parts =>
        [
            "Head",
            "Weapon",
            "Exit",
        ],
        CharacterAppearanceMode.ColorParts =>
        [
            "Weapon",
            "Body",
            colorLayer == 0 ? "Hair" : "Face",
            "Shield",
            "Arm",
            "Leg",
            "Exit",
        ],
        CharacterAppearanceMode.Size =>
        [
            editSize == 2 ? "Small" : "Large",
            "Keep",
            "Exit",
        ],
        CharacterAppearanceMode.PartAdjustment or
            CharacterAppearanceMode.ColorAdjustment =>
        [
            "Next",
            "Prev",
            "Keep",
            "Exit",
        ],
        CharacterAppearanceMode.Confirmation =>
        [
            "Yes",
            "No",
        ],
        _ => throw new InvalidOperationException(
            $"Unknown appearance mode {Mode}."),
    };

    public void MoveSelection(int amount)
    {
        Selection = SelectionCursor.Move(
            Selection,
            amount,
            Options.Count);
    }

    public void Activate()
    {
        switch (Mode)
        {
            case CharacterAppearanceMode.Main:
                ActivateMain();
                return;
            case CharacterAppearanceMode.Parts:
                ActivateParts();
                return;
            case CharacterAppearanceMode.ColorParts:
                ActivateColorPart();
                return;
            case CharacterAppearanceMode.Size:
                ActivateSize();
                return;
            case CharacterAppearanceMode.PartAdjustment:
                ActivatePartAdjustment();
                return;
            case CharacterAppearanceMode.ColorAdjustment:
                ActivateColorAdjustment();
                return;
            case CharacterAppearanceMode.Confirmation:
                if (Selection == 0)
                {
                    Completed = true;
                }
                else
                {
                    Mode = CharacterAppearanceMode.Main;
                    Selection = 0;
                }
                return;
            default:
                throw new InvalidOperationException(
                    $"Cannot activate {Mode}.");
        }
    }

    public void Cancel()
    {
        switch (Mode)
        {
            case CharacterAppearanceMode.Parts or
                CharacterAppearanceMode.ColorParts:
                Mode = CharacterAppearanceMode.Main;
                Selection = 0;
                return;
            case CharacterAppearanceMode.Size:
                Character.Appearance.IconSize = editSize;
                Mode = CharacterAppearanceMode.Main;
                Selection = 0;
                return;
            case CharacterAppearanceMode.PartAdjustment:
                if (editingHead)
                {
                    Character.Appearance.IconHead = editHead;
                }
                else
                {
                    Character.Appearance.IconBody = editBody;
                }
                Mode = CharacterAppearanceMode.Parts;
                Selection = editingHead ? 0 : 1;
                return;
            case CharacterAppearanceMode.ColorAdjustment:
                Character.Appearance.SetIconColor(
                    colorSlot,
                    editColors[colorSlot]);
                Mode = CharacterAppearanceMode.ColorParts;
                Selection = colorSlot switch
                {
                    5 => 0,
                    0 => 1,
                    3 => 2,
                    4 => 3,
                    1 => 4,
                    2 => 5,
                    _ => 0,
                };
                return;
            case CharacterAppearanceMode.Confirmation:
                Mode = CharacterAppearanceMode.Main;
                Selection = 0;
                return;
            case CharacterAppearanceMode.Main:
                Mode = CharacterAppearanceMode.Confirmation;
                Selection = 1;
                return;
        }
    }

    public void Type(char value)
    {
        var normalized = char.ToUpperInvariant(value);
        var index = Options
            .ToList()
            .FindIndex(option =>
                option.Length > 0 &&
                char.ToUpperInvariant(option[0]) == normalized);
        if (index >= 0)
        {
            Selection = index;
            Activate();
        }
    }

    private void ActivateMain()
    {
        switch (Selection)
        {
            case 0:
                Mode = CharacterAppearanceMode.Parts;
                Selection = 0;
                return;
            case 1:
            case 2:
                colorLayer = Selection - 1;
                Mode = CharacterAppearanceMode.ColorParts;
                Selection = 0;
                return;
            case 3:
                editSize = Character.Appearance.IconSize;
                Mode = CharacterAppearanceMode.Size;
                Selection = 0;
                return;
            case 4:
                Mode = CharacterAppearanceMode.Confirmation;
                Selection = 1;
                return;
        }
    }

    private void ActivateParts()
    {
        if (Selection == 2)
        {
            Mode = CharacterAppearanceMode.Main;
            Selection = 0;
            return;
        }
        editingHead = Selection == 0;
        editHead = Character.Appearance.IconHead;
        editBody = Character.Appearance.IconBody;
        Mode = CharacterAppearanceMode.PartAdjustment;
        Selection = 0;
    }

    private void ActivateColorPart()
    {
        if (Selection == 6)
        {
            Mode = CharacterAppearanceMode.Main;
            Selection = colorLayer == 0 ? 1 : 2;
            return;
        }
        colorSlot = Selection switch
        {
            0 => 5,
            1 => 0,
            2 => 3,
            3 => 4,
            4 => 1,
            5 => 2,
            _ => 0,
        };
        editColors = Character.Appearance.IconColors.ToArray();
        Mode = CharacterAppearanceMode.ColorAdjustment;
        Selection = 0;
    }

    private void ActivateSize()
    {
        switch (Selection)
        {
            case 0:
                Character.Appearance.IconSize =
                    Character.Appearance.IconSize == 2
                        ? (byte)1
                        : (byte)2;
                return;
            case 1:
                editSize = Character.Appearance.IconSize;
                Mode = CharacterAppearanceMode.Main;
                Selection = 3;
                return;
            case 2:
                Character.Appearance.IconSize = editSize;
                Mode = CharacterAppearanceMode.Main;
                Selection = 3;
                return;
        }
    }

    private void ActivatePartAdjustment()
    {
        var max = editingHead ? 13 : 31;
        switch (Selection)
        {
            case 0:
                SetPart(editingHead, checked((byte)((CurrentPart + 1) % (max + 1))));
                return;
            case 1:
                SetPart(
                    editingHead,
                    checked((byte)((CurrentPart + max) % (max + 1))));
                return;
            case 2:
                editHead = Character.Appearance.IconHead;
                editBody = Character.Appearance.IconBody;
                Mode = CharacterAppearanceMode.Parts;
                Selection = editingHead ? 0 : 1;
                return;
            case 3:
                Cancel();
                return;
        }
    }

    private byte CurrentPart =>
        editingHead
            ? Character.Appearance.IconHead
            : Character.Appearance.IconBody;

    private void SetPart(bool head, byte value)
    {
        if (head)
        {
            Character.Appearance.IconHead = value;
        }
        else
        {
            Character.Appearance.IconBody = value;
        }
    }

    private void ActivateColorAdjustment()
    {
        var color = Character.Appearance.IconColors[colorSlot];
        var low = color & 0x0F;
        var high = (color >> 4) & 0x0F;
        switch (Selection)
        {
            case 0:
                if (colorLayer == 0)
                {
                    low = (low + 1) & 0x0F;
                }
                else
                {
                    high = (high + 1) & 0x0F;
                }
                Character.Appearance.SetIconColor(
                    colorSlot,
                    (byte)((high << 4) | low));
                return;
            case 1:
                if (colorLayer == 0)
                {
                    low = (low - 1) & 0x0F;
                }
                else
                {
                    high = (high - 1) & 0x0F;
                }
                Character.Appearance.SetIconColor(
                    colorSlot,
                    (byte)((high << 4) | low));
                return;
            case 2:
                editColors = Character.Appearance.IconColors.ToArray();
                Mode = CharacterAppearanceMode.ColorParts;
                Selection = colorSlot switch
                {
                    5 => 0,
                    0 => 1,
                    3 => 2,
                    4 => 3,
                    1 => 4,
                    2 => 5,
                    _ => 0,
                };
                return;
            case 3:
                Cancel();
                return;
        }
    }
}
