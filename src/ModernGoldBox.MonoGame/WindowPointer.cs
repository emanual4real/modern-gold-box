using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Input;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// The mouse with its position relative to the window. MonoGame's <see cref="Mouse.GetState()"/> takes the screen-wide pointer position
/// and subtracts the window's position when SDL does not report mouse focus; under Wayland the screen-wide position is not real, so the
/// pointer could land far outside the window (seen 2026-12-23: x = -1449 with the window at x = 1920) and no click reached a menu.
/// SDL_GetMouseState gives the position SDL keeps from the window's own pointer events, so this uses it when SDL can be found, and keeps
/// MonoGame's buttons and wheel.
/// </summary>
public static unsafe class WindowPointer
{
    private static readonly delegate* unmanaged[Cdecl]<int*, int*, uint> GetMouseState = Load();

    /// <summary>The mouse, its position read from SDL relative to the window when SDL is available.</summary>
    public static MouseState GetState()
    {
        var state = Mouse.GetState();
        if (GetMouseState == null)
        {
            return state;
        }

        int x;
        int y;
        _ = GetMouseState(&x, &y);
        return new MouseState(
            x,
            y,
            state.ScrollWheelValue,
            state.LeftButton,
            state.MiddleButton,
            state.RightButton,
            state.XButton1,
            state.XButton2,
            state.HorizontalScrollWheelValue);
    }

    private static delegate* unmanaged[Cdecl]<int*, int*, uint> Load()
    {
        foreach (var name in Candidates())
        {
            if (NativeLibrary.TryLoad(name, out var handle) && NativeLibrary.TryGetExport(handle, "SDL_GetMouseState", out var export))
            {
                return (delegate* unmanaged[Cdecl]<int*, int*, uint>)export;
            }
        }

        return null;
    }

    // MonoGame has already loaded SDL from its runtimes folder; asking for the same library by name returns that copy.
    private static IEnumerable<string> Candidates()
    {
        string[] names = OperatingSystem.IsWindows() ? ["SDL2.dll"]
            : OperatingSystem.IsMacOS() ? ["libSDL2-2.0.0.dylib", "libSDL2.dylib"]
            : ["libSDL2-2.0.so.0", "libSDL2.so"];
        foreach (var name in names)
        {
            yield return name;
        }

        var baseDirectory = AppContext.BaseDirectory;
        var runtimes = Path.Combine(baseDirectory, "runtimes");
        if (Directory.Exists(runtimes))
        {
            foreach (var name in names)
            {
                foreach (var path in Directory.EnumerateFiles(runtimes, name, SearchOption.AllDirectories)
                             .Where(path => path.Contains(RuntimeInformation.RuntimeIdentifier.Split('-')[0], StringComparison.Ordinal)
                                 && path.Contains(RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant(), StringComparison.Ordinal)))
                {
                    yield return path;
                }
            }
        }

        foreach (var name in names)
        {
            yield return Path.Combine(baseDirectory, name);
        }

    }
}
