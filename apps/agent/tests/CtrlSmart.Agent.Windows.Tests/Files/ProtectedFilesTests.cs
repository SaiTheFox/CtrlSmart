using System.Security.AccessControl;
using System.Security.Principal;
using CtrlSmart.Agent.Windows.Files;

namespace CtrlSmart.Agent.Windows.Tests.Files;

public sealed class ProtectedFilesTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("ctrlsmart-files-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void WriteAllBytes_CurrentUserOnly_GrantsOnlyTheCurrentUserAndBlocksInheritance()
    {
        var path = Path.Combine(_directory, "secret.bin");

        ProtectedFiles.WriteAllBytes(path, [1, 2, 3], FileAccessPolicy.CurrentUserOnly);

        var security = new FileInfo(path).GetAccessControl();
        var rules = security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .ToList();
        using var identity = WindowsIdentity.GetCurrent();
        var rule = Assert.Single(rules);
        Assert.Equal(identity.User, rule.IdentityReference);
        Assert.True(security.AreAccessRulesProtected);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(path));
    }

    [Fact]
    public void WriteAllBytes_ExistingFile_IsReplacedAndNoTemporaryFileRemains()
    {
        var path = Path.Combine(_directory, "config.json");
        ProtectedFiles.WriteAllBytes(path, [1], FileAccessPolicy.CurrentUserOnly);

        ProtectedFiles.WriteAllBytes(path, [2, 2], FileAccessPolicy.CurrentUserOnly);

        Assert.Equal([2, 2], File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public void WriteAllBytes_PolicyExcludesTheWriter_MovesIntoPlaceWithOnlyThePolicyRules()
    {
        // The elevated installer writes the SYSTEM-only credentials file without being SYSTEM.
        var path = Path.Combine(_directory, "credentials.bin");
        ProtectedFiles.WriteAllBytes(path, [1], FileAccessPolicy.SystemOnly);

        ProtectedFiles.WriteAllBytes(path, [2, 2], FileAccessPolicy.SystemOnly);

        var rules = new FileInfo(path).GetAccessControl()
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .ToList();
        var rule = Assert.Single(rules);
        Assert.Equal(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, domainSid: null), rule.IdentityReference);
        Assert.Single(Directory.GetFiles(_directory));
        Assert.Throws<UnauthorizedAccessException>(() => File.ReadAllBytes(path));
    }

    [Fact]
    public void EnsureDirectory_ExistingDirectory_ReplacesInheritedRules()
    {
        // A directory created first by someone else (or inheriting from its parent) gets its
        // access list replaced, not merged.
        var path = Directory.CreateDirectory(Path.Combine(_directory, "data")).FullName;

        ProtectedFiles.EnsureDirectory(path, FileAccessPolicy.CurrentUserOnly);

        var security = new DirectoryInfo(path).GetAccessControl();
        var rules = security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));
        Assert.Single(rules);
        Assert.True(security.AreAccessRulesProtected);
    }
}
