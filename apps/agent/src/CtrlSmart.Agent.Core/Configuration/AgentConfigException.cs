namespace CtrlSmart.Agent.Core.Configuration;

/// <summary>
/// <c>agent.json</c> is missing, unreadable or invalid. The message says what to fix and
/// never contains secrets.
/// </summary>
public sealed class AgentConfigException : Exception
{
    /// <summary>Creates the exception.</summary>
    public AgentConfigException()
    {
    }

    /// <summary>Creates the exception with a message for the operator.</summary>
    public AgentConfigException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the underlying failure.</summary>
    public AgentConfigException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
