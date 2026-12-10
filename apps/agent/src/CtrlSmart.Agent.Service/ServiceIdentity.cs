namespace CtrlSmart.Agent.Service;

/// <summary>How the service is registered with the Service Control Manager.</summary>
internal static class ServiceIdentity
{
    /// <summary>Service key name. The install scripts must use the same value.</summary>
    public const string Name = "CtrlSmartAgent";
}
