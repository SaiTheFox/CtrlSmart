namespace CtrlSmart.Agent.Core;

/// <summary>Where the agent keeps its configuration, credentials and logs (brief §8.7).</summary>
/// <param name="DataDirectory">Root directory; everything else lives under it.</param>
public sealed record AgentDataPaths(string DataDirectory)
{
    /// <summary><c>C:\ProgramData\CtrlSmart</c>, used by the installed service.</summary>
    public static AgentDataPaths Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "CtrlSmart"));

    /// <summary><c>agent.json</c>: the server URL and log level.</summary>
    public string ConfigFile => Path.Combine(DataDirectory, "agent.json");

    /// <summary><c>credentials.bin</c>: the device id and secret, protected.</summary>
    public string CredentialsFile => Path.Combine(DataDirectory, "credentials.bin");

    /// <summary>Rolling log files of the service and the desktop helper.</summary>
    public string LogsDirectory => Path.Combine(DataDirectory, "logs");
}
