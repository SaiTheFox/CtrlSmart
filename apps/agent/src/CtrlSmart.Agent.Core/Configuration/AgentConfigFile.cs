using System.Text.Json;

namespace CtrlSmart.Agent.Core.Configuration;

/// <summary>Reads and writes <c>agent.json</c>, validating on both paths.</summary>
public static class AgentConfigFile
{
    /// <summary>Loads and validates the config at <paramref name="path"/>.</summary>
    /// <exception cref="AgentConfigException">The file is missing, malformed or invalid.</exception>
    public static AgentConfig Load(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new AgentConfigException($"Cannot read {path}. Is the agent enrolled?", exception);
        }

        AgentConfig? config;
        try
        {
            config = JsonSerializer.Deserialize(json, AgentConfigJsonContext.Default.AgentConfig);
        }
        catch (JsonException exception)
        {
            throw new AgentConfigException($"{path} is not valid: {exception.Message}", exception);
        }

        if (config is null)
        {
            throw new AgentConfigException($"{path} is empty.");
        }

        ThrowIfInvalid(config, path);
        return config;
    }

    /// <summary>Serializes a validated config. The caller decides how the file is protected.</summary>
    /// <exception cref="AgentConfigException">The config is invalid.</exception>
    public static string Serialize(AgentConfig config)
    {
        ThrowIfInvalid(config, "The configuration");
        return JsonSerializer.Serialize(config, AgentConfigJsonContext.Default.AgentConfig);
    }

    private static void ThrowIfInvalid(AgentConfig config, string source)
    {
        var problems = AgentConfigValidator.Validate(config);
        if (problems.Count > 0)
        {
            throw new AgentConfigException($"{source} is not valid: {string.Join(" ", problems)}");
        }
    }
}
