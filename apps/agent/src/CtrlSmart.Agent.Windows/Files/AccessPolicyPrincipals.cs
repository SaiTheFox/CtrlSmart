using System.Security.Principal;

namespace CtrlSmart.Agent.Windows.Files;

/// <summary>The accounts each <see cref="FileAccessPolicy"/> grants access to (files, directories and pipes).</summary>
internal static class AccessPolicyPrincipals
{
    public static SecurityIdentifier System { get; } = new(WellKnownSidType.LocalSystemSid, domainSid: null);

    public static SecurityIdentifier Administrators { get; } = new(WellKnownSidType.BuiltinAdministratorsSid, domainSid: null);

    public static IReadOnlyList<SecurityIdentifier> For(FileAccessPolicy policy) => policy switch
    {
        FileAccessPolicy.SystemOnly => [System],
        FileAccessPolicy.SystemAndAdministrators => [System, Administrators],
        FileAccessPolicy.CurrentUserOnly => [CurrentUser()],
        _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown access policy."),
    };

    public static SecurityIdentifier CurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User ?? throw new InvalidOperationException("The current Windows identity has no user SID.");
    }
}
