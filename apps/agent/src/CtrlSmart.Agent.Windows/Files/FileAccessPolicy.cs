namespace CtrlSmart.Agent.Windows.Files;

/// <summary>Who may open a file or directory the agent creates (brief §8.7).</summary>
public enum FileAccessPolicy
{
    /// <summary>LocalSystem only. For the device credentials.</summary>
    SystemOnly,

    /// <summary>LocalSystem and the Administrators group. For the data directory and config.</summary>
    SystemAndAdministrators,

    /// <summary>
    /// The current user only. Development mode (<c>--dev-data-dir</c>), where the agent runs
    /// in a console as the developer instead of as LocalSystem.
    /// </summary>
    CurrentUserOnly,
}
