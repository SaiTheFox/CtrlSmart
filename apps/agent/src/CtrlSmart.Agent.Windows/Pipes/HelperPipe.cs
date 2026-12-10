using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using CtrlSmart.Agent.Windows.Files;
using Windows.Win32;

namespace CtrlSmart.Agent.Windows.Pipes;

/// <summary>
/// The per-session pipe between the service and the helper (brief §8.4): one instance, an
/// access list of SYSTEM only (the developer in dev mode), and a name nobody else can have
/// created first.
/// </summary>
public static class HelperPipe
{
    /// <summary>A new, unguessable pipe name for a session: <c>ctrlsmart-&lt;sessionId&gt;-&lt;random&gt;</c>.</summary>
    public static string NewName(Guid sessionId) => $"ctrlsmart-{sessionId:D}-{Guid.NewGuid():N}";

    /// <summary>Creates the server end. Fails if a pipe with that name already exists.</summary>
    public static NamedPipeServerStream CreateServer(string name, FileAccessPolicy policy)
    {
        var security = new PipeSecurity();
        foreach (var principal in AccessPolicyPrincipals.For(policy))
        {
            security.AddAccessRule(new PipeAccessRule(principal, PipeAccessRights.FullControl, AccessControlType.Allow));
        }

        return NamedPipeServerStreamAcl.Create(
            name,
            PipeDirection.InOut,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            // FirstPipeInstance: refuse to join an instance someone else created under our name.
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance,
            inBufferSize: 0,
            outBufferSize: 0,
            security);
    }

    /// <summary>The process id of the connected client, so the service can check it is its own helper.</summary>
    public static int ClientProcessId(NamedPipeServerStream pipe)
    {
        ArgumentNullException.ThrowIfNull(pipe);
        return PInvoke.GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var processId)
            ? (int)processId
            : throw new Win32Exception(Marshal.GetLastPInvokeError(), "GetNamedPipeClientProcessId failed.");
    }
}
