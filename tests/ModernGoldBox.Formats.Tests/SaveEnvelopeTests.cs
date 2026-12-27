using System.Text;
using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

public sealed class SaveEnvelopeTests
{
    private sealed record Payload(int Gold, string[] Names);

    private static readonly SaveHeader Header =
        new(SaveEnvelope.SaveFormat, 2, "test-game");

    [Fact]
    public void WritesTheHeaderFirstThenTheGamesFields()
    {
        var text = Encoding.UTF8.GetString(
            SaveEnvelope.Write(Header, new Payload(5, ["a"])));

        var format = text.IndexOf("\"format\"", StringComparison.Ordinal);
        var version = text.IndexOf("\"version\"", StringComparison.Ordinal);
        var game = text.IndexOf("\"game\"", StringComparison.Ordinal);
        var gold = text.IndexOf("\"gold\"", StringComparison.Ordinal);
        Assert.True(format >= 0 && format < version);
        Assert.True(version < game);
        Assert.True(game < gold);
    }

    [Fact]
    public void RoundTripsHeaderAndPayload()
    {
        var data = SaveEnvelope.Write(Header, new Payload(5, ["a", "b"]));

        var (header, payload) = SaveEnvelope.Read<Payload>(
            data,
            SaveEnvelope.SaveFormat,
            "test-game",
            currentVersion: 2);

        Assert.Equal(Header, header);
        Assert.Equal(5, payload.Gold);
        Assert.Equal(["a", "b"], payload.Names);
    }

    [Fact]
    public void ReadsAnOlderVersionButNotANewerOne()
    {
        var older = SaveEnvelope.Write(
            Header with { Version = 1 },
            new Payload(1, []));
        var newer = SaveEnvelope.Write(
            Header with { Version = 3 },
            new Payload(1, []));

        Assert.Equal(
            1,
            SaveEnvelope.Read<Payload>(
                older, SaveEnvelope.SaveFormat, "test-game", 2).Header.Version);
        Assert.Throws<InvalidDataException>(() =>
            SaveEnvelope.Read<Payload>(
                newer, SaveEnvelope.SaveFormat, "test-game", 2));
    }

    [Fact]
    public void RefusesAnotherGameOrFormat()
    {
        var data = SaveEnvelope.Write(Header, new Payload(1, []));

        Assert.Throws<InvalidDataException>(() =>
            SaveEnvelope.Read<Payload>(
                data, SaveEnvelope.SaveFormat, "other-game", 2));
        Assert.Throws<InvalidDataException>(() =>
            SaveEnvelope.Read<Payload>(
                data, SaveEnvelope.CharacterFormat, "test-game", 2));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("{\"version\":1,\"game\":\"test-game\"}")]
    [InlineData("{\"format\":\"modern-gold-box.save\",\"game\":\"test-game\"}")]
    [InlineData("{\"format\":\"modern-gold-box.save\",\"version\":\"1\",\"game\":\"test-game\"}")]
    [InlineData("{\"format\":\"modern-gold-box.save\",\"version\":0,\"game\":\"test-game\"}")]
    [InlineData("{\"format\":\"modern-gold-box.save\",\"version\":1,\"game\":\"test-game\",\"gold\":\"x\"}")]
    public void RejectsMalformedFiles(string text)
    {
        Assert.Throws<InvalidDataException>(() =>
            SaveEnvelope.Read<Payload>(
                Encoding.UTF8.GetBytes(text),
                SaveEnvelope.SaveFormat,
                "test-game",
                2));
    }

    [Fact]
    public void RejectsAFileOverTheSizeLimitOnReadAndWrite()
    {
        var data = SaveEnvelope.Write(Header, new Payload(1, ["abc"]));

        Assert.Throws<InvalidDataException>(() =>
            SaveEnvelope.Read<Payload>(
                data,
                SaveEnvelope.SaveFormat,
                "test-game",
                2,
                maximumLength: data.Length - 1));
        Assert.Throws<InvalidDataException>(() =>
            SaveEnvelope.Write(
                Header,
                new Payload(1, ["abc"]),
                maximumLength: 10));
    }

    [Fact]
    public void RefusesAPayloadThatDefinesAHeaderField()
    {
        Assert.Throws<ArgumentException>(() =>
            SaveEnvelope.Write(Header, new { Game = "x", Gold = 1 }));
    }

    [Theory]
    [InlineData("", 1, "g")]
    [InlineData("f", 0, "g")]
    [InlineData("f", 1, "")]
    public void RefusesAnIncompleteHeaderOnWrite(
        string format,
        int version,
        string game)
    {
        Assert.Throws<ArgumentException>(() =>
            SaveEnvelope.Write(
                new SaveHeader(format, version, game),
                new Payload(1, [])));
    }

    [Fact]
    public void UpgradesAnOlderFileBeforeReadingItsFields()
    {
        var data = SaveEnvelope.Write(
            Header with { Version = 1 },
            new Payload(5, ["a"]));

        var (header, payload) = SaveEnvelope.Read<Payload>(
            data,
            SaveEnvelope.SaveFormat,
            "test-game",
            currentVersion: 2,
            upgrade: (from, root) =>
            {
                Assert.Equal(1, from);
                root["gold"] = root["gold"]!.GetValue<int>() * 10;
                return root;
            });

        Assert.Equal(1, header.Version);
        Assert.Equal(50, payload.Gold);
    }

    [Fact]
    public void DoesNotUpgradeAFileOfTheCurrentVersion()
    {
        var data = SaveEnvelope.Write(Header, new Payload(5, ["a"]));

        var (_, payload) = SaveEnvelope.Read<Payload>(
            data,
            SaveEnvelope.SaveFormat,
            "test-game",
            currentVersion: 2,
            upgrade: (_, _) => throw new InvalidOperationException());

        Assert.Equal(5, payload.Gold);
    }
}
