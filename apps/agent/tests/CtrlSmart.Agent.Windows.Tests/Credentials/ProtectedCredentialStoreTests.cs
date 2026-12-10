using CtrlSmart.Agent.Core.Credentials;
using CtrlSmart.Agent.Windows.Credentials;
using CtrlSmart.Agent.Windows.Files;

namespace CtrlSmart.Agent.Windows.Tests.Credentials;

public sealed class ProtectedCredentialStoreTests : IDisposable
{
    private const string Secret = "test-secret-not-real-0123456789abcdefghijklm";

    private readonly string _directory = Directory.CreateTempSubdirectory("ctrlsmart-creds-").FullName;

    private string FilePath => Path.Combine(_directory, "credentials.bin");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Load_NoFile_ReturnsNull()
    {
        Assert.Null(Store().Load());
    }

    [Fact]
    public void Save_ThenLoad_RoundTrips_AndTheFileIsNotPlaintext()
    {
        var credentials = new DeviceCredentials(Guid.NewGuid(), Secret);

        Store().Save(credentials);

        Assert.Equal(credentials, Store().Load());
        var raw = File.ReadAllBytes(FilePath);
        Assert.DoesNotContain(Secret, System.Text.Encoding.UTF8.GetString(raw), StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CorruptFile_ThrowsAndSuggestsReEnrolling()
    {
        File.WriteAllBytes(FilePath, [1, 2, 3, 4]);

        var exception = Assert.Throws<CredentialStoreException>(() => Store().Load());

        Assert.Contains("re-enroll", exception.Message, StringComparison.Ordinal);
    }

    private ProtectedCredentialStore Store() => new(FilePath, FileAccessPolicy.CurrentUserOnly);
}
