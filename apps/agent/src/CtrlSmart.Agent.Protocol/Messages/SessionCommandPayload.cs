using System.Collections.Frozen;
using System.Text.Json.Serialization;

namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>
/// Payload of <c>session.command</c>: the technician asks the endpoint to run one command
/// (ADR-0012). Only acted on while control is on.
/// </summary>
/// <param name="Command">One of <see cref="SessionCommands"/>.</param>
public sealed record SessionCommandPayload(string Command)
{
    /// <summary>The command is one the protocol names.</summary>
    [JsonIgnore]
    public bool IsValid => SessionCommands.All.Contains(Command);
}

/// <summary>Command names. Mirrors <c>SESSION_COMMANDS</c>.</summary>
public static class SessionCommands
{
    /// <summary>Show the Windows security screen, as Ctrl+Alt+Del does.</summary>
    public const string CtrlAltDel = "ctrl_alt_del";

    /// <summary>Lock the console session.</summary>
    public const string Lock = "lock";

    /// <summary>Sign the console session's user out.</summary>
    public const string SignOut = "sign_out";

    /// <summary>Restart the machine, closing apps without saving.</summary>
    public const string Restart = "restart";

    /// <summary>Shut the machine down, closing apps without saving.</summary>
    public const string ShutDown = "shut_down";

    /// <summary>Every name above.</summary>
    public static FrozenSet<string> All { get; } =
        new[] { CtrlAltDel, Lock, SignOut, Restart, ShutDown }.ToFrozenSet(StringComparer.Ordinal);
}
