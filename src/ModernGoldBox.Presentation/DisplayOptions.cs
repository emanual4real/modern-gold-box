namespace ModernGoldBox.Presentation;

public sealed class DisplayOptions
{
    public bool IntegerScaling { get; private set; } =
        true;

    public bool Fullscreen { get; private set; }

    public bool HighContrast { get; private set; }

    public void ToggleIntegerScaling() =>
        IntegerScaling = !IntegerScaling;

    public void ToggleFullscreen() =>
        Fullscreen = !Fullscreen;

    public void ToggleHighContrast() =>
        HighContrast = !HighContrast;
}
