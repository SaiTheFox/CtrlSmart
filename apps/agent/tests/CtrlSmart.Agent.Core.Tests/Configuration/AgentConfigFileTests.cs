using CtrlSmart.Agent.Core.Configuration;

namespace CtrlSmart.Agent.Core.Tests.Configuration;

public sealed class AgentConfigFileTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("ctrlsmart-config-").FullName;

    private string ConfigPath => Path.Combine(_directory, "agent.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Load_ValidFile_ReturnsConfig()
    {
        File.WriteAllText(ConfigPath, """{ "serverUrl": "https://agent.example.com", "logLevel": "Debug" }""");

        var config = AgentConfigFile.Load(ConfigPath);

        Assert.Equal(new Uri("https://agent.example.com"), config.ServerUrl);
        Assert.Equal("Debug", config.LogLevel);
    }

    [Theory]
    [InlineData("""{ "logLevel": "Debug" }""")]
    [InlineData("""{ "serverUrl": null }""")]
    [InlineData("""{ "serverUrl": "http://agent.example.com" }""")]
    [InlineData("""{ "serverUrl": "https://agent.example.com", "logLevel": "Loud" }""")]
    [InlineData("not json")]
    public void Load_InvalidFile_ThrowsWithPath(string json)
    {
        File.WriteAllText(ConfigPath, json);

        var exception = Assert.Throws<AgentConfigException>(() => AgentConfigFile.Load(ConfigPath));

        Assert.Contains(ConfigPath, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingFile_ExplainsEnrollment()
    {
        var exception = Assert.Throws<AgentConfigException>(() => AgentConfigFile.Load(ConfigPath));

        Assert.Contains("enrolled", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Serialize_ThenLoad_RoundTrips()
    {
        var config = new AgentConfig(new Uri("http://localhost:8787"));
        File.WriteAllText(ConfigPath, AgentConfigFile.Serialize(config));

        Assert.Equal(config, AgentConfigFile.Load(ConfigPath));
    }
}
