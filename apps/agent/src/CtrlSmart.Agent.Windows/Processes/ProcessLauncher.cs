using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;

namespace CtrlSmart.Agent.Windows.Processes;

/// <summary>
/// Starts the desktop helper (brief §8.5): as SYSTEM in the console session when the service
/// runs in Session 0, or as an ordinary child process in development. Either way the process
/// starts suspended, joins a kill-on-close job, and only then runs, so it is never outside the job.
/// </summary>
public static class ProcessLauncher
{
    /// <summary>The interactive window station and desktop of a session: the user's normal desktop.</summary>
    private const string UserDesktop = @"winsta0\default";

    private const PROCESS_CREATION_FLAGS CreationFlags =
        PROCESS_CREATION_FLAGS.CREATE_SUSPENDED | PROCESS_CREATION_FLAGS.CREATE_UNICODE_ENVIRONMENT;

    /// <summary>Starts <paramref name="applicationPath"/> with <paramref name="arguments"/>.</summary>
    /// <param name="applicationPath">Full path of the executable.</param>
    /// <param name="arguments">Command-line arguments, already quoted.</param>
    /// <param name="targetSessionId">
    /// Session to start it in, using a copy of this process's (SYSTEM) token. Null starts it in
    /// this process's own session with its own token (development mode).
    /// </param>
    /// <exception cref="Win32Exception">A Win32 call failed; the message names it.</exception>
    public static unsafe LaunchedProcess Launch(string applicationPath, string arguments, uint? targetSessionId)
    {
        var job = KillOnCloseJob.Create();
        try
        {
            Span<char> commandLine = $"\"{applicationPath}\" {arguments}\0".ToCharArray();
            var workingDirectory = Path.GetDirectoryName(applicationPath);
            PROCESS_INFORMATION info;
            fixed (char* desktop = UserDesktop)
            {
                var startup = new STARTUPINFOW { cb = (uint)sizeof(STARTUPINFOW), lpDesktop = desktop };
                var created = targetSessionId is { } sessionId
                    ? CreateAsSystemInSession(sessionId, applicationPath, ref commandLine, workingDirectory, startup, out info)
                    : PInvoke.CreateProcess(applicationPath, ref commandLine, null, null, false, CreationFlags, null, workingDirectory, startup, out info);
                if (!created)
                {
                    throw new Win32Exception(Marshal.GetLastPInvokeError(), "Creating the helper process failed.");
                }
            }

            return Start(job, info);
        }
        catch
        {
            job.Dispose();
            throw;
        }
    }

    private static unsafe BOOL CreateAsSystemInSession(
        uint sessionId,
        string applicationPath,
        ref Span<char> commandLine,
        string? workingDirectory,
        in STARTUPINFOW startup,
        out PROCESS_INFORMATION info)
    {
        using var token = PrimaryTokenForSession(sessionId);
        return PInvoke.CreateProcessAsUser(
            token, applicationPath, ref commandLine, null, null, false, CreationFlags, null, workingDirectory, startup, out info);
    }

    /// <summary>
    /// Copies this process's token and moves the copy to <paramref name="sessionId"/> (needs
    /// SeTcbPrivilege, which LocalSystem has).
    /// </summary>
    private static unsafe SafeFileHandle PrimaryTokenForSession(uint sessionId)
    {
        using var currentProcess = new SafeProcessHandle(PInvoke.GetCurrentProcess(), ownsHandle: false);
        if (!PInvoke.OpenProcessToken(
                currentProcess,
                TOKEN_ACCESS_MASK.TOKEN_DUPLICATE | TOKEN_ACCESS_MASK.TOKEN_QUERY,
                out var processToken))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "OpenProcessToken failed.");
        }

        using (processToken)
        {
            if (!PInvoke.DuplicateTokenEx(
                    processToken,
                    TOKEN_ACCESS_MASK.TOKEN_ALL_ACCESS,
                    null,
                    SECURITY_IMPERSONATION_LEVEL.SecurityImpersonation,
                    TOKEN_TYPE.TokenPrimary,
                    out var primaryToken))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "DuplicateTokenEx failed.");
            }

            var sessionBytes = new ReadOnlySpan<byte>(&sessionId, sizeof(uint));
            if (!PInvoke.SetTokenInformation(primaryToken, TOKEN_INFORMATION_CLASS.TokenSessionId, sessionBytes))
            {
                var error = Marshal.GetLastPInvokeError();
                primaryToken.Dispose();
                throw new Win32Exception(error, "SetTokenInformation(TokenSessionId) failed.");
            }

            return primaryToken;
        }
    }

    /// <summary>Puts the suspended process in the job, lets it run, and hands over ownership.</summary>
    private static LaunchedProcess Start(KillOnCloseJob job, PROCESS_INFORMATION info)
    {
        using var processHandle = new SafeProcessHandle(info.hProcess, ownsHandle: true);
        // .NET has no public SafeThreadHandle; SafeProcessHandle only CloseHandle()s, which is all a thread handle needs.
        using var threadHandle = new SafeProcessHandle(info.hThread, ownsHandle: true);
        try
        {
            job.Assign(processHandle);
        }
        catch
        {
            // Outside the job it would not die with us; it never ran, so end it here.
            PInvoke.TerminateProcess(processHandle, LaunchedProcess.TerminatedExitCode);
            throw;
        }

        // Opened while we still hold the creation handle, so the id cannot have been reused.
        var process = Process.GetProcessById((int)info.dwProcessId);
        if (PInvoke.ResumeThread(threadHandle) == uint.MaxValue)
        {
            var error = Marshal.GetLastPInvokeError();
            job.Terminate(LaunchedProcess.TerminatedExitCode);
            process.Dispose();
            throw new Win32Exception(error, "ResumeThread failed.");
        }

        return new LaunchedProcess(job, process);
    }
}
