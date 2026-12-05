using Microsoft.Xna.Framework;

namespace ChampionsOfKrynn.MonoGame;

internal static class EgaPalette
{
    public static Color Color(byte index) =>
        index switch
        {
            0 => Microsoft.Xna.Framework.Color.Black,
            1 => new(0, 0, 170),
            2 => new(0, 170, 0),
            3 => new(0, 170, 170),
            4 => new(170, 0, 0),
            5 => new(170, 0, 170),
            6 => new(170, 85, 0),
            7 => new(170, 170, 170),
            8 => new(85, 85, 85),
            9 => new(85, 85, 255),
            10 => new(85, 255, 85),
            11 => new(85, 255, 255),
            12 => new(255, 85, 85),
            13 => new(255, 85, 255),
            14 => new(255, 255, 85),
            _ => Microsoft.Xna.Framework.Color.White,
        };
}
