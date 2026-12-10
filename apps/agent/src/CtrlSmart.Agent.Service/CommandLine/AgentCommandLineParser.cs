namespace CtrlSmart.Agent.Service.CommandLine;

/// <summary>
/// Parses the few arguments the agent takes. Hand-written: three options do not justify a
/// command-line library dependency.
/// </summary>
internal static class AgentCommandLineParser
{
    /// <summary>Shown with every usage error.</summary>
    public const string Usage = """
        Usage:
          CtrlSmart.Agent.Service [--dev-data-dir <dir>]
          CtrlSmart.Agent.Service enroll --server-url <url> --token <token> [--force] [--dev-data-dir <dir>]
        """;

    private const string EnrollVerb = "enroll";

    /// <summary>Parses <paramref name="args"/>; never throws.</summary>
    public static AgentCommand Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var isEnroll = args.Count > 0 && args[0] == EnrollVerb;
        var options = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (var index = isEnroll ? 1 : 0; index < args.Count; index++)
        {
            var name = args[index];
            if (name == "--force")
            {
                options[name] = null;
                continue;
            }

            if (name is not ("--dev-data-dir" or "--server-url" or "--token") || index + 1 >= args.Count)
            {
                return new UsageError($"Unexpected or incomplete argument '{name}'.");
            }

            options[name] = args[++index];
        }

        var devDataDirectory = options.GetValueOrDefault("--dev-data-dir");
        return isEnroll ? ParseEnroll(options, devDataDirectory) : ParseRun(options, devDataDirectory);
    }

    private static AgentCommand ParseRun(Dictionary<string, string?> options, string? devDataDirectory) =>
        options.Keys.Any(name => name != "--dev-data-dir")
            ? new UsageError("--server-url, --token and --force are only valid with 'enroll'.")
            : new RunCommand { DevDataDirectory = devDataDirectory };

    private static AgentCommand ParseEnroll(Dictionary<string, string?> options, string? devDataDirectory)
    {
        if (!Uri.TryCreate(options.GetValueOrDefault("--server-url"), UriKind.Absolute, out var serverUrl))
        {
            return new UsageError("enroll needs --server-url with an absolute URL.");
        }

        var token = options.GetValueOrDefault("--token");
        if (string.IsNullOrWhiteSpace(token))
        {
            return new UsageError("enroll needs --token.");
        }

        return new EnrollCommand(serverUrl, token.Trim(), options.ContainsKey("--force"))
        {
            DevDataDirectory = devDataDirectory,
        };
    }
}
