using System.Globalization;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Json;

namespace CtrlSmart.Agent.Core.Logging;

/// <summary>
/// Builds the Serilog logger both agent processes use. Files are JSON lines so the
/// structured properties survive; the console (dev mode) gets a readable template.
/// </summary>
public static class AgentLogging
{
    /// <summary>Daily files kept before the oldest is deleted (brief §8.7).</summary>
    private const int RetainedFileCount = 7;

    /// <summary>Size at which a file rolls over early (brief §8.7).</summary>
    private const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private const string ConsoleTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    /// <summary>Creates the logger. The caller owns it and must dispose it to flush the file.</summary>
    /// <param name="logDirectory">Directory for the log files; created if missing.</param>
    /// <param name="fileNamePrefix">
    /// <c>service</c>, <c>enroll</c> or <c>desktop</c>. Files are named <c>&lt;prefix&gt;-yyyyMMdd.log</c>, and the
    /// prefix is recorded as the <c>component</c> property of every event.
    /// </param>
    /// <param name="writeToConsole">Also write to the console (when run interactively).</param>
    /// <param name="minimumLevel">Events below this level are dropped.</param>
    public static Logger CreateLogger(
        string logDirectory,
        string fileNamePrefix,
        bool writeToConsole,
        LogEventLevel minimumLevel = LogEventLevel.Information)
    {
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Is(minimumLevel)
            .Enrich.WithProperty("component", fileNamePrefix)
            .WriteTo.File(
                formatter: new JsonFormatter(renderMessage: true),
                path: Path.Combine(logDirectory, $"{fileNamePrefix}-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFileCount,
                fileSizeLimitBytes: MaxFileSizeBytes,
                rollOnFileSizeLimit: true);

        if (writeToConsole)
        {
            configuration = configuration.WriteTo.Console(
                outputTemplate: ConsoleTemplate,
                formatProvider: CultureInfo.InvariantCulture);
        }

        return configuration.CreateLogger();
    }
}
