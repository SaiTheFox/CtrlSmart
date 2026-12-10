using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.System.JobObjects;

namespace CtrlSmart.Agent.Windows.Processes;

/// <summary>
/// A Job object that terminates every process in it when its last handle closes, so the helper
/// can never outlive the service, even if the service crashes (brief §8.2: "never leave an orphan").
/// </summary>
internal sealed class KillOnCloseJob : IDisposable
{
    private readonly SafeFileHandle _handle;

    private KillOnCloseJob(SafeFileHandle handle) => _handle = handle;

    public static unsafe KillOnCloseJob Create()
    {
        var handle = PInvoke.CreateJobObject(lpJobAttributes: null, lpName: null);
        if (handle.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "CreateJobObject failed.");
        }

        var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
        limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        var bytes = new ReadOnlySpan<byte>(&limits, sizeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
        if (!PInvoke.SetInformationJobObject(handle, JOBOBJECTINFOCLASS.JobObjectExtendedLimitInformation, bytes))
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new Win32Exception(error, "SetInformationJobObject failed.");
        }

        return new KillOnCloseJob(handle);
    }

    public void Assign(SafeHandle process)
    {
        if (!PInvoke.AssignProcessToJobObject(_handle, process))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "AssignProcessToJobObject failed.");
        }
    }

    /// <summary>Ends every process in the job now.</summary>
    public void Terminate(uint exitCode) => PInvoke.TerminateJobObject(_handle, exitCode);

    public void Dispose() => _handle.Dispose();
}
