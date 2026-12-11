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
          CtrlSmart.Agent.Service [--dev-data-dir <dir> [--helper-path <exe>]]
          CtrlSmart.Agent.Service enroll --server-url <url> (--token <token> | --installer-path <msi>) [--force | --keep-existing] [--dev-data-dir <dir>]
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
            if (name is "--force" or "--keep-existing")
            {
                options[name] = null;
                continue;
            }

            if (name is not ("--dev-data-dir" or "--helper-path" or "--server-url" or "--token" or "--installer-path")
                || index + 1 >= args.Count)
            {
                return new UsageError($"Unexpected or incomplete argument '{name}'.");
            }

            options[name] = args[++index];
        }

        var devDataDirectory = options.GetValueOrDefault("--dev-data-dir");
        return isEnroll ? ParseEnroll(options, devDataDirectory) : ParseRun(options, devDataDirectory);
    }

    private static AgentCommand ParseRun(Dictionary<string, string?> options, string? devDataDirectory)
    {
        if (options.Keys.Any(name => name is not ("--dev-data-dir" or "--helper-path")))
        {
            return new UsageError("--server-url, --token, --installer-path, --force and --keep-existing are only valid with 'enroll'.");
        }

        var helperPath = options.GetValueOrDefault("--helper-path");
        return helperPath is not null && devDataDirectory is null
            ? new UsageError("--helper-path is only valid with --dev-data-dir.")
            : new RunCommand { DevDataDirectory = devDataDirectory, HelperPath = helperPath };
    }

    private static AgentCommand ParseEnroll(Dictionary<string, string?> options, string? devDataDirectory)
    {
        if (options.ContainsKey("--helper-path"))
        {
            return new UsageError("--helper-path is not valid with 'enroll'.");
        }

        if (!Uri.TryCreate(options.GetValueOrDefault("--server-url"), UriKind.Absolute, out var serverUrl))
        {
            return new UsageError("enroll needs --server-url with an absolute URL.");
        }

        // The MSI always passes --token, empty when the token is in its file name instead.
        var token = options.GetValueOrDefault("--token")?.Trim() ?? string.Empty;
        var installerPath = options.GetValueOrDefault("--installer-path");
        if (token.Length == 0 && string.IsNullOrWhiteSpace(installerPath))
        {
            return new UsageError("enroll needs --token, or --installer-path for an installer downloaded with a token.");
        }

        var force = options.ContainsKey("--force");
        var keepExisting = options.ContainsKey("--keep-existing");
        if (force && keepExisting)
        {
            return new UsageError("--force and --keep-existing cannot be used together.");
        }

        return new EnrollCommand(serverUrl, token, force, keepExisting, string.IsNullOrWhiteSpace(installerPath) ? null : installerPath)
        {
            DevDataDirectory = devDataDirectory,
        };
    }
}
