namespace CtrlSmart.Agent.Core.Ipc;

/// <summary>
/// The desktop helper's command line, written by the service and read by the helper:
/// <c>--pipe &lt;name&gt; --session-id &lt;guid&gt; --log-dir &lt;dir&gt;</c>.
/// </summary>
/// <param name="PipeName">Pipe to connect back to (without the <c>\\.\pipe\</c> prefix).</param>
/// <param name="SessionId">The remote session this helper serves.</param>
/// <param name="LogDirectory">Where the helper writes <c>desktop-*.log</c>.</param>
public sealed record HelperCommandLine(string PipeName, Guid SessionId, string LogDirectory)
{
    /// <summary>The arguments as one command-line string, each value quoted.</summary>
    public string Format() =>
        $"--pipe {Quote(PipeName)} --session-id {SessionId:D} --log-dir {Quote(LogDirectory)}";

    /// <summary>Parses the helper's arguments; null when any is missing or malformed.</summary>
    public static HelperCommandLine? Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index + 1 < args.Count; index += 2)
        {
            values[args[index]] = args[index + 1];
        }

        return args.Count == 6
            && values.TryGetValue("--pipe", out var pipe) && pipe.Length > 0
            && values.TryGetValue("--session-id", out var session) && Guid.TryParse(session, out var sessionId)
            && values.TryGetValue("--log-dir", out var logDirectory) && Path.IsPathFullyQualified(logDirectory)
            ? new HelperCommandLine(pipe, sessionId, logDirectory)
            : null;
    }

    // A trailing backslash would escape the closing quote under Windows argument parsing
    // ("C:\dir\" reads as C:\dir"), so it is dropped; the paths mean the same without it.
    private static string Quote(string value) =>
        value.Contains('"', StringComparison.Ordinal)
            ? throw new ArgumentException("Helper arguments cannot contain quotes.", nameof(value))
            : $"\"{value.TrimEnd('\\')}\"";
}
