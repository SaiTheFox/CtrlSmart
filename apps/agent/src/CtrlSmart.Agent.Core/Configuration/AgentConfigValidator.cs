using System.Collections.Frozen;

namespace CtrlSmart.Agent.Core.Configuration;

/// <summary>Rules every <see cref="AgentConfig"/> must meet before the agent uses it.</summary>
public static class AgentConfigValidator
{
    private static readonly FrozenSet<string> LoopbackHosts =
        new[] { "localhost", "127.0.0.1", "[::1]" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> LogLevels =
        new[] { "Verbose", "Debug", "Information", "Warning", "Error", "Fatal" }
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the problems with <paramref name="config"/>; empty when it is valid.</summary>
    public static IReadOnlyList<string> Validate(AgentConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var problems = new List<string>();
        var url = config.ServerUrl;
        if (!url.IsAbsoluteUri)
        {
            problems.Add("serverUrl must be an absolute URL.");
        }
        else if (url.Scheme != Uri.UriSchemeHttps && !(url.Scheme == Uri.UriSchemeHttp && IsLoopback(url)))
        {
            // The device secret travels in a header; plain HTTP is only acceptable to a local dev server.
            problems.Add("serverUrl must use https (http is allowed only for localhost).");
        }
        else if (!string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.Fragment) || !string.IsNullOrEmpty(url.UserInfo))
        {
            problems.Add("serverUrl must not contain a query, fragment or user info.");
        }

        if (config.LogLevel is not null && !LogLevels.Contains(config.LogLevel))
        {
            problems.Add($"logLevel must be one of: {string.Join(", ", LogLevels.Order(StringComparer.Ordinal))}.");
        }

        return problems;
    }

    private static bool IsLoopback(Uri url) => LoopbackHosts.Contains(url.Host) || url.IsLoopback;
}
