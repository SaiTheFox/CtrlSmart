using System.Text.RegularExpressions;

namespace CtrlSmart.Agent.Service.Enrollment;

/// <summary>
/// Reads the enrollment token from the name of an MSI the dashboard downloaded with one built in:
/// <c>CtrlSmart.Agent-0.1.0-x64_&lt;token&gt;.msi</c> (ADR-0011). The token travels in the file name
/// because changing the MSI's contents would break its signature.
/// </summary>
internal static partial class InstallerFileName
{
    /// <summary>
    /// The token in <paramref name="installerPath"/>'s file name, or null when it has none. Browsers
    /// add " (1)" or "(1)" when a file of the same name exists, so that suffix is allowed.
    /// </summary>
    public static string? TryGetToken(string installerPath)
    {
        ArgumentNullException.ThrowIfNull(installerPath);
        var match = TokenInName().Match(Path.GetFileName(installerPath));
        return match.Success ? match.Groups["token"].Value : null;
    }

    [GeneratedRegex(
        @"^CtrlSmart\.Agent-\d+\.\d+\.\d+-x64_(?<token>[A-Za-z0-9_-]{16,128}) ?(\(\d+\))?\.msi$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex TokenInName();
}
