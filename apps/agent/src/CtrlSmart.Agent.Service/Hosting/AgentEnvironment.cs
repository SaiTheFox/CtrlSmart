using CtrlSmart.Agent.Core;
using CtrlSmart.Agent.Service.CommandLine;
using CtrlSmart.Agent.Windows.Files;

namespace CtrlSmart.Agent.Service.Hosting;

/// <summary>
/// Where the agent keeps its files and who may read them: ProgramData with SYSTEM-only
/// credentials when installed, or a developer's directory in dev mode (brief §8.7).
/// </summary>
/// <param name="Paths">The data directory layout.</param>
/// <param name="IsDevMode">True with <c>--dev-data-dir</c>.</param>
/// <param name="HelperPath">Full path of <c>CtrlSmart.Agent.Desktop.exe</c>.</param>
internal sealed record AgentEnvironment(AgentDataPaths Paths, bool IsDevMode, string HelperPath)
{
    /// <summary>The helper's file name; installed next to the service executable.</summary>
    public const string HelperFileName = "CtrlSmart.Agent.Desktop.exe";

    /// <summary>Policy for the data directory and <c>agent.json</c>.</summary>
    public FileAccessPolicy DirectoryPolicy =>
        IsDevMode ? FileAccessPolicy.CurrentUserOnly : FileAccessPolicy.SystemAndAdministrators;

    /// <summary>Policy for <c>credentials.bin</c>.</summary>
    public FileAccessPolicy CredentialsPolicy =>
        IsDevMode ? FileAccessPolicy.CurrentUserOnly : FileAccessPolicy.SystemOnly;

    /// <summary>Resolves the environment for a command line.</summary>
    public static AgentEnvironment For(AgentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var helperPath = command.HelperPath is null
            ? Path.Combine(AppContext.BaseDirectory, HelperFileName)
            : Path.GetFullPath(command.HelperPath);
        return command.DevDataDirectory is null
            ? new AgentEnvironment(AgentDataPaths.Default, IsDevMode: false, helperPath)
            : new AgentEnvironment(new AgentDataPaths(Path.GetFullPath(command.DevDataDirectory)), IsDevMode: true, helperPath);
    }
}
