namespace CtrlSmart.Agent.Service.CommandLine;

/// <summary>What the executable was asked to do.</summary>
internal abstract record AgentCommand
{
    /// <summary>
    /// <c>--dev-data-dir</c>: keep config, credentials and logs in this directory, readable only
    /// by the current user, instead of ProgramData. Development in a console only.
    /// </summary>
    public string? DevDataDirectory { get; init; }

    /// <summary>
    /// <c>--helper-path</c> (dev mode only): the desktop helper to launch, when it is not next to
    /// this executable (as with <c>dotnet run</c>, where each project builds to its own folder).
    /// </summary>
    public string? HelperPath { get; init; }
}

/// <summary>Run the agent: as a Windows service when the SCM started it, otherwise in the console.</summary>
internal sealed record RunCommand : AgentCommand;

/// <summary>
/// <c>enroll --server-url &lt;url&gt; (--token &lt;token&gt; | --installer-path &lt;msi&gt;) [--force | --keep-existing]</c>:
/// write the config, exchange the token for device credentials and store them. Run once by the
/// install script or the MSI, elevated.
/// </summary>
/// <param name="ServerUrl">The agent API base URL.</param>
/// <param name="EnrollmentToken">The one-time token, or empty to take it from <paramref name="InstallerPath"/>. Kept in memory only.</param>
/// <param name="Force">Replace existing credentials (creates a new device on the server).</param>
/// <param name="KeepExisting">
/// When already enrolled, keep that enrollment and succeed. The MSI passes it, so reinstalling
/// or upgrading with a token on an enrolled machine works instead of failing the install.
/// </param>
/// <param name="InstallerPath">
/// The MSI being installed. When no token is given, it is read from the file name of an
/// installer the dashboard downloaded with one built in (ADR-0011). The path holds the token.
/// </param>
internal sealed record EnrollCommand(
    Uri ServerUrl, string EnrollmentToken, bool Force, bool KeepExisting = false, string? InstallerPath = null) : AgentCommand
{
    /// <inheritdoc />
    public override string ToString() =>
        $"EnrollCommand {{ ServerUrl = {ServerUrl}, EnrollmentToken = [redacted], Force = {Force}, KeepExisting = {KeepExisting}, InstallerPath = {(InstallerPath is null ? "null" : "[redacted]")} }}";
}

/// <summary>The arguments could not be understood.</summary>
/// <param name="Message">What was wrong, for the user.</param>
internal sealed record UsageError(string Message) : AgentCommand;
