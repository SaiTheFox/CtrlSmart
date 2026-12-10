namespace CtrlSmart.Agent.Core;

/// <summary>Well-known agent locations on the endpoint (brief §8.7).</summary>
public static class AgentPaths
{
    /// <summary><c>C:\ProgramData\CtrlSmart</c>: configuration, credentials and logs.</summary>
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "CtrlSmart");

    /// <summary>Rolling log files of the service and the desktop helper.</summary>
    public static string LogsDirectory { get; } = Path.Combine(DataDirectory, "logs");
}
