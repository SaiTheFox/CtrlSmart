using System.Text;
using CtrlSmart.Agent.Core.Configuration;
using CtrlSmart.Agent.Core.Credentials;
using CtrlSmart.Agent.Service.CommandLine;
using CtrlSmart.Agent.Service.Hosting;
using CtrlSmart.Agent.Service.Identity;
using CtrlSmart.Agent.Windows.Files;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Enrollment;

/// <summary>
/// Runs <c>enroll</c>: writes <c>agent.json</c>, exchanges the token for credentials and
/// stores them protected. The token is only ever held in memory (brief §8.7). The caller has
/// already secured the data directory (it must, before anything, logs included, writes there).
/// </summary>
internal sealed partial class EnrollCommandRunner(
    AgentEnvironment environment,
    ICredentialStore credentials,
    EnrollmentClient client,
    ILogger<EnrollCommandRunner> logger)
{
    /// <summary>Process exit codes, documented for the install script and the MSI.</summary>
    public static class ExitCodes
    {
        /// <summary>Enrolled, or already enrolled with <c>--keep-existing</c>.</summary>
        public const int Enrolled = 0;

        /// <summary>The server URL or the existing config is invalid.</summary>
        public const int InvalidConfig = 2;

        /// <summary>Credentials exist and <c>--force</c> was not given.</summary>
        public const int AlreadyEnrolled = 3;

        /// <summary>The server refused the token or could not be reached.</summary>
        public const int EnrollmentFailed = 4;

        /// <summary>No token was given and the installer's file name holds none.</summary>
        public const int NoToken = 5;
    }

    /// <summary>Runs the command and returns the process exit code.</summary>
    public async Task<int> RunAsync(EnrollCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        string configJson;
        try
        {
            configJson = AgentConfigFile.Serialize(new AgentConfig(command.ServerUrl));
        }
        catch (AgentConfigException exception)
        {
            LogInvalidConfig(logger, exception.Message);
            return ExitCodes.InvalidConfig;
        }

        if (!command.Force && HasCredentials())
        {
            if (command.KeepExisting)
            {
                LogKeptExisting(logger, environment.Paths.CredentialsFile);
                return ExitCodes.Enrolled;
            }

            LogAlreadyEnrolled(logger, environment.Paths.CredentialsFile);
            return ExitCodes.AlreadyEnrolled;
        }

        var token = command.EnrollmentToken.Length > 0
            ? command.EnrollmentToken
            : command.InstallerPath is null ? null : InstallerFileName.TryGetToken(command.InstallerPath);
        if (token is null)
        {
            LogNoToken(logger);
            return ExitCodes.NoToken;
        }

        DeviceCredentials enrolled;
        try
        {
            enrolled = await client.EnrollAsync(command.ServerUrl, token, DeviceIdentity.Read(), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (EnrollmentException exception)
        {
            LogEnrollmentFailed(logger, exception.Message);
            return ExitCodes.EnrollmentFailed;
        }

        credentials.Save(enrolled);
        ProtectedFiles.WriteAllBytes(environment.Paths.ConfigFile, Encoding.UTF8.GetBytes(configJson), environment.DirectoryPolicy);
        LogEnrolled(logger, enrolled.DeviceId, command.ServerUrl);
        return ExitCodes.Enrolled;
    }

    private bool HasCredentials()
    {
        try
        {
            return credentials.Load() is not null;
        }
        catch (CredentialStoreException)
        {
            // Unusable credentials are as good as none; enrolling again replaces them.
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Invalid server URL: {Problem}")]
    private static partial void LogInvalidConfig(ILogger logger, string problem);

    [LoggerMessage(Level = LogLevel.Error, Message = "Already enrolled ({CredentialsFile} exists). Pass --force to enroll again as a new device.")]
    private static partial void LogAlreadyEnrolled(ILogger logger, string credentialsFile);

    [LoggerMessage(Level = LogLevel.Information, Message = "Already enrolled ({CredentialsFile} exists); keeping that enrollment and its server URL.")]
    private static partial void LogKeptExisting(ILogger logger, string credentialsFile);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "No enrollment token: none was given, and the installer's file name has none. Download the installer again from the dashboard after creating a token, or pass ENROLLMENTTOKEN.")]
    private static partial void LogNoToken(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Enrollment failed: {Reason}")]
    private static partial void LogEnrollmentFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Enrolled as device {DeviceId} with {ServerUrl}")]
    private static partial void LogEnrolled(ILogger logger, Guid deviceId, Uri serverUrl);
}
