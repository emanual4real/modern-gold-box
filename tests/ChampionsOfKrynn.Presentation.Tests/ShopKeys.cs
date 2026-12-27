using System.Runtime.CompilerServices;
using ChampionsOfKrynn.Presentation.Shop;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>Drives a shop or temple with keys, as the desktop host does, and reads the canvas back.</summary>
internal static class ShopKeys
{
    public const char Enter = '\r';
    public const char Escape = (char)27;

    private static readonly ConditionalWeakTable<ShopScreenSession, IndexedCanvas> Canvases = [];

    public static IndexedCanvas Canvas(this ShopScreenSession shop)
    {
        if (!Canvases.TryGetValue(shop, out var canvas))
        {
            canvas = new IndexedCanvas(320, 200);
            Canvases.Add(shop, canvas);
            shop.Open(CharacterViewKeys.Font(), canvas);
        }
        return canvas;
    }

    public static void Press(this ShopScreenSession shop, string keys)
    {
        shop.Canvas();
        foreach (var key in keys)
        {
            shop.PressKey(key);
        }
    }

    public static void Down(this ShopScreenSession shop, int times = 1)
    {
        shop.Canvas();
        for (var time = 0; time < times; time++)
        {
            shop.PressKey((char)80, true);
        }
    }

    public static void Up(this ShopScreenSession shop)
    {
        shop.Canvas();
        shop.PressKey((char)72, true);
    }

    /// <summary>Lets the messages run out.</summary>
    public static void Wait(this ShopScreenSession shop)
    {
        shop.Canvas();
        for (var message = 0; message < 4; message++)
        {
            shop.Advance(60_000);
        }
    }

    public static string Row(this ShopScreenSession shop, int row) => CharacterViewKeys.Read(shop.Canvas(), row);
}
