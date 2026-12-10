namespace CtrlSmart.Agent.Core.Credentials;

/// <summary>Persists the device credentials, protected at rest (brief §8.7).</summary>
public interface ICredentialStore
{
    /// <summary>Returns the stored credentials, or null when the agent has not enrolled.</summary>
    /// <exception cref="CredentialStoreException">The file exists but cannot be read or decrypted.</exception>
    DeviceCredentials? Load();

    /// <summary>Stores the credentials, replacing any previous ones.</summary>
    void Save(DeviceCredentials credentials);
}
