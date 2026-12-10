using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CtrlSmart.Agent.Core.Credentials;
using CtrlSmart.Agent.Windows.Files;

namespace CtrlSmart.Agent.Windows.Credentials;

/// <summary>
/// Stores the device credentials in one file, DPAPI-encrypted with the machine key and
/// readable only by the principals of <paramref name="policy"/> (brief §8.7). The access
/// list is the real protection; DPAPI makes a copied file useless on another machine.
/// </summary>
/// <param name="path">The credentials file, normally <c>C:\ProgramData\CtrlSmart\credentials.bin</c>.</param>
/// <param name="policy">Who may read it: SYSTEM only when installed, the developer in dev mode.</param>
public sealed class ProtectedCredentialStore(string path, FileAccessPolicy policy) : ICredentialStore
{
    /// <summary>Not a secret: separates this blob from other DPAPI data on the machine.</summary>
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CtrlSmart.Agent.DeviceCredentials.v1");

    /// <inheritdoc />
    public DeviceCredentials? Load()
    {
        byte[] protectedBytes;
        try
        {
            protectedBytes = File.ReadAllBytes(path);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CredentialStoreException($"Cannot read {path}.", exception);
        }

        try
        {
            var json = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.LocalMachine);
            var stored = JsonSerializer.Deserialize(json, StoredCredentialsJsonContext.Default.StoredCredentials);
            return stored is null || stored.DeviceSecret.Length == 0
                ? throw new CredentialStoreException($"{path} is empty.")
                : new DeviceCredentials(stored.DeviceId, stored.DeviceSecret);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            throw new CredentialStoreException(
                $"{path} cannot be decrypted or is corrupt. It may come from another machine; re-enroll the agent.",
                exception);
        }
    }

    /// <inheritdoc />
    public void Save(DeviceCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        var json = JsonSerializer.SerializeToUtf8Bytes(
            new StoredCredentials(credentials.DeviceId, credentials.DeviceSecret),
            StoredCredentialsJsonContext.Default.StoredCredentials);
        var protectedBytes = ProtectedData.Protect(json, Entropy, DataProtectionScope.LocalMachine);
        CryptographicOperations.ZeroMemory(json);
        ProtectedFiles.WriteAllBytes(path, protectedBytes, policy);
    }
}

/// <summary>The on-disk shape, kept apart from <see cref="DeviceCredentials"/> so it can evolve.</summary>
internal sealed record StoredCredentials(Guid DeviceId, string DeviceSecret);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(StoredCredentials))]
internal sealed partial class StoredCredentialsJsonContext : JsonSerializerContext;
