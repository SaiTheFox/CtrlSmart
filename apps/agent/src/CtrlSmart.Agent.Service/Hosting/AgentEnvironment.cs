using CtrlSmart.Agent.Core;
using CtrlSmart.Agent.Windows.Files;

namespace CtrlSmart.Agent.Service.Hosting;

/// <summary>
/// Where the agent keeps its files and who may read them: ProgramData with SYSTEM-only
/// credentials when installed, or a developer's directory in dev mode (brief §8.7).
/// </summary>
/// <param name="Paths">The data directory layout.</param>
/// <param name="IsDevMode">True with <c>--dev-data-dir</c>.</param>
internal sealed record AgentEnvironment(AgentDataPaths Paths, bool IsDevMode)
{
    /// <summary>Policy for the data directory and <c>agent.json</c>.</summary>
    public FileAccessPolicy DirectoryPolicy =>
        IsDevMode ? FileAccessPolicy.CurrentUserOnly : FileAccessPolicy.SystemAndAdministrators;

    /// <summary>Policy for <c>credentials.bin</c>.</summary>
    public FileAccessPolicy CredentialsPolicy =>
        IsDevMode ? FileAccessPolicy.CurrentUserOnly : FileAccessPolicy.SystemOnly;

    /// <summary>Resolves the environment for a command line.</summary>
    public static AgentEnvironment For(string? devDataDirectory) =>
        devDataDirectory is null
            ? new AgentEnvironment(AgentDataPaths.Default, IsDevMode: false)
            : new AgentEnvironment(new AgentDataPaths(Path.GetFullPath(devDataDirectory)), IsDevMode: true);
}
