namespace CtrlSmart.Agent.Core.Credentials;

/// <summary>The credentials file exists but cannot be used (unreadable, corrupt, or from another machine).</summary>
public sealed class CredentialStoreException : Exception
{
    /// <summary>Creates the exception.</summary>
    public CredentialStoreException()
    {
    }

    /// <summary>Creates the exception with a message for the operator.</summary>
    public CredentialStoreException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the underlying failure.</summary>
    public CredentialStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
