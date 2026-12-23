using System.Text.Json;

namespace DeathKnightsOfKrynn.Formats.Tests;

/// <summary>Compares character parts (which are mutable classes without value equality) by the values of their properties.</summary>
internal static class AssertValue
{
    public static string Json<T>(T value) => JsonSerializer.Serialize(value);

    public static void Equal<T>(T expected, T actual) => Assert.Equal(Json(expected), Json(actual));
}
