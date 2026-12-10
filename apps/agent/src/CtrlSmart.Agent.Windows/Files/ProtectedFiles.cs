using System.Security.AccessControl;
using System.Security.Principal;

namespace CtrlSmart.Agent.Windows.Files;

/// <summary>
/// Creates directories and files with an explicit, non-inherited access list, so a file
/// is never readable by more principals than its <see cref="FileAccessPolicy"/> allows,
/// not even for an instant.
/// </summary>
public static class ProtectedFiles
{
    /// <summary>
    /// Creates <paramref name="path"/> if needed and (re)applies the policy and owner. Re-applying
    /// matters: under ProgramData a standard user could have created the directory first, and as
    /// its owner could otherwise loosen the access list again later.
    /// </summary>
    public static void EnsureDirectory(string path, FileAccessPolicy policy)
    {
        var security = new DirectorySecurity();
        ApplyRules(security, policy, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit);
        security.SetOwner(Owner(policy));
        var directory = new DirectoryInfo(path);
        if (directory.Exists)
        {
            directory.SetAccessControl(security);
        }
        else
        {
            directory.Create(security);
        }
    }

    /// <summary>
    /// Writes <paramref name="contents"/> to <paramref name="path"/>: first to a temporary file
    /// created with the policy's access list, then moved over the target, so readers never see
    /// a half-written file.
    /// </summary>
    public static void WriteAllBytes(string path, ReadOnlySpan<byte> contents, FileAccessPolicy policy)
    {
        var security = new FileSecurity();
        ApplyRules(security, policy, InheritanceFlags.None);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileInfo(temporaryPath).Create(
                FileMode.CreateNew,
                FileSystemRights.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.WriteThrough,
                security))
            {
                stream.Write(contents);
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static void ApplyRules(FileSystemSecurity security, FileAccessPolicy policy, InheritanceFlags inheritance)
    {
        // Protected: drop whatever the parent would have passed down.
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var principal in Principals(policy))
        {
            security.AddAccessRule(new FileSystemAccessRule(
                principal,
                FileSystemRights.FullControl,
                inheritance,
                PropagationFlags.None,
                AccessControlType.Allow));
        }
    }

    private static IEnumerable<IdentityReference> Principals(FileAccessPolicy policy)
    {
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, domainSid: null);
        return policy switch
        {
            FileAccessPolicy.SystemOnly => [system],
            FileAccessPolicy.SystemAndAdministrators =>
                [system, new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, domainSid: null)],
            FileAccessPolicy.CurrentUserOnly => [CurrentUser()],
            _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown file access policy."),
        };
    }

    /// <summary>Administrators own the installed agent's directory; the developer owns a dev one.</summary>
    private static SecurityIdentifier Owner(FileAccessPolicy policy) =>
        policy == FileAccessPolicy.CurrentUserOnly
            ? CurrentUser()
            : new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, domainSid: null);

    private static SecurityIdentifier CurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User ?? throw new InvalidOperationException("The current Windows identity has no user SID.");
    }
}
