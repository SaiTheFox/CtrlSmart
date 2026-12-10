using System.Reflection;

namespace CtrlSmart.Agent.Core;

/// <summary>The agent's version, set once for every project in Directory.Build.props.</summary>
public static class AgentVersion
{
    /// <summary>The informational version, e.g. <c>0.1.0</c> or <c>0.1.0+&lt;commit&gt;</c>.</summary>
    public static string Current { get; } =
        typeof(AgentVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion ?? "0.0.0";
}
