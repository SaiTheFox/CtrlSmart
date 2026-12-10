using CtrlSmart.Agent.Core.Configuration;
using CtrlSmart.Agent.Core.Logging;
using CtrlSmart.Agent.Service.CommandLine;
using CtrlSmart.Agent.Service.Enrollment;
using CtrlSmart.Agent.Service.Hosting;
using CtrlSmart.Agent.Windows.Credentials;
using CtrlSmart.Agent.Windows.Files;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging;
using Serilog.Events;
using Serilog.Extensions.Logging;

// One executable, two jobs: `enroll` (run once by the install script) and running the agent,
// either as the Windows service or, during development, in a console.
var command = AgentCommandLineParser.Parse(args);
if (command is UsageError usage)
{
    await Console.Error.WriteLineAsync($"{usage.Message}{Environment.NewLine}{AgentCommandLineParser.Usage}");
    return 1;
}

var runningAsService = WindowsServiceHelpers.IsWindowsService();
if (runningAsService && command.DevDataDirectory is not null)
{
    // Dev mode loosens file permissions to the current user; never as the real service.
    return 1;
}

var environment = AgentEnvironment.For(command.DevDataDirectory);

if (command is EnrollCommand enroll)
{
    // Secure the data directory before the logger creates logs/ inside it with inherited permissions.
    ProtectedFiles.EnsureDirectory(environment.Paths.DataDirectory, environment.DirectoryPolicy);
    using var enrollLogger = AgentLogging.CreateLogger(environment.Paths.LogsDirectory, "enroll", writeToConsole: true);
    using var loggerFactory = new SerilogLoggerFactory(enrollLogger);
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    var runner = new EnrollCommandRunner(
        environment,
        new ProtectedCredentialStore(environment.Paths.CredentialsFile, environment.CredentialsPolicy),
        new EnrollmentClient(http),
        loggerFactory.CreateLogger<EnrollCommandRunner>());
    return await runner.RunAsync(enroll, CancellationToken.None);
}

AgentConfig? config = null;
string? configProblem = null;
try
{
    config = AgentConfigFile.Load(environment.Paths.ConfigFile);
}
catch (AgentConfigException exception)
{
    configProblem = exception.Message;
}

var level = Enum.TryParse<LogEventLevel>(config?.LogLevel, ignoreCase: true, out var parsed) ? parsed : LogEventLevel.Information;
using var logger = AgentLogging.CreateLogger(environment.Paths.LogsDirectory, "service", writeToConsole: !runningAsService, level);
if (config is null)
{
    logger.Fatal("Cannot start: {Problem}", configProblem);
    return 1;
}

await ServiceHost.RunAsync(args, environment, config, logger);
return 0;
