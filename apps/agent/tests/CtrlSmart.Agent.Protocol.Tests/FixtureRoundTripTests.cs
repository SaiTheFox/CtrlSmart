using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CtrlSmart.Agent.Protocol.Tests;

/// <summary>
/// Keeps the C# records in step with packages/protocol: every shared fixture must read into
/// the typed records and write back to the same JSON, field for field.
/// </summary>
public sealed class FixtureRoundTripTests
{
    private const string FixtureExtension = ".json";

    private static readonly string FixturesDirectory = Path.Combine(AppContext.BaseDirectory, "fixtures");

    public static TheoryData<string> FixtureFileNames() =>
        new(Directory.GetFiles(FixturesDirectory, $"*{FixtureExtension}").Select(Path.GetFileName).OfType<string>());

    [Theory]
    [MemberData(nameof(FixtureFileNames))]
    public void Fixture_RoundTripsThroughTypedRecords_Unchanged(string fileName)
    {
        var original = File.ReadAllText(Path.Combine(FixturesDirectory, fileName));

        var envelope = JsonSerializer.Deserialize(original, ProtocolJsonContext.Default.Envelope);
        Assert.NotNull(envelope);
        Assert.Equal(Path.GetFileNameWithoutExtension(fileName), envelope.Type);
        Assert.True(MessageCatalog.TryGetPayloadContract(envelope.Type, out var payloadContract));

        var payload = envelope.Payload.Deserialize(payloadContract);
        var rewritten = envelope with { Payload = JsonSerializer.SerializeToElement(payload, payloadContract) };
        var output = JsonSerializer.SerializeToNode(rewritten, ProtocolJsonContext.Default.Envelope);

        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(original), output),
            $"Round trip changed {fileName}:\n{output}");
    }

    [Fact]
    public void FixturesDirectory_ContainsFixtures()
    {
        Assert.NotEmpty(FixtureFileNames());
    }

    [Fact]
    public void EveryKnownMessageType_HasAFixture()
    {
        foreach (var type in MessageCatalog.KnownTypes)
        {
            Assert.True(
                File.Exists(Path.Combine(FixturesDirectory, type + FixtureExtension)),
                $"No fixture for message type '{type}'.");
        }
    }

    [Fact]
    public void EveryMessageTypeConstant_IsInTheCatalog()
    {
        var constants = typeof(MessageTypes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!);

        Assert.Equal(constants.Order(), MessageCatalog.KnownTypes.Order());
    }
}
