namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The interface state behind the zone-0 VIEW_3D word ($4BE6).
/// eclmenu.pas:WriteGbvm, lines 655-662: when a script writes a value
/// that differs from the word's, previousLocationType takes the current
/// interfaceState, and interfaceState becomes OVERLAND (value 0) or
/// VIEW_3D (any other value). A write of the same value changes neither.
/// </summary>
public interface IGbvmInterfaceWindow
{
    /// <summary>
    /// The word changed; <paramref name="view3D"/> is whether its new
    /// value is nonzero. The word already holds the new value.
    /// </summary>
    void View3DChanged(bool view3D);
}
