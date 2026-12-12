using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;

namespace CtrlSmart.Agent.Windows.Desktops;

/// <summary>
/// A thread that runs work on the input desktop, moving to whichever desktop has input before
/// each piece of work (see <see cref="InputDesktop"/>). The helper injects input through one, so
/// <c>SendInput</c> reaches the Ctrl+Alt+Del screen, UAC prompts and the lock screen too
/// (ADR-0012). Callers wait for their work to finish and get its exception, as with a direct call.
/// </summary>
public sealed class InputDesktopThread : IDisposable
{
    private readonly BlockingCollection<WorkItem> _work = new();
    private readonly Thread _thread;
    private bool _disposed;

    /// <summary>Starts the thread.</summary>
    /// <param name="name">Thread name, for debuggers and dumps.</param>
    public InputDesktopThread(string name)
    {
        _thread = new Thread(Run) { IsBackground = true, Name = name };
        _thread.Start();
    }

    /// <summary>Runs <paramref name="work"/> on the thread and waits for it; rethrows its exception.</summary>
    /// <exception cref="ObjectDisposedException">The thread was disposed.</exception>
    public void Invoke(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var item = new WorkItem(work);
        _work.Add(item);
        item.Done.Wait();
        item.Failure?.Throw();
    }

    /// <summary>Runs <paramref name="work"/> on the thread and returns its result; rethrows its exception.</summary>
    /// <exception cref="ObjectDisposedException">The thread was disposed.</exception>
    public T Invoke<T>(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        T result = default!;
        // A block body, so this is the Action overload: `() => result = work()` is a Func<T>
        // and would call this method again.
        Invoke(() => { result = work(); });
        return result;
    }

    /// <summary>Finishes the work already queued, then stops the thread.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _work.CompleteAdding();
        _thread.Join();
        _work.Dispose();
    }

    private void Run()
    {
        foreach (var item in _work.GetConsumingEnumerable())
        {
            InputDesktop.AttachCurrentThread();
            try
            {
                item.Work();
            }
            catch (Exception exception)
            {
                // Not swallowed: the waiting caller rethrows it on its own thread.
                item.Failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                item.Done.Set();
            }
        }
    }

    private sealed class WorkItem(Action work) : IDisposable
    {
        public Action Work { get; } = work;

        public ManualResetEventSlim Done { get; } = new();

        public ExceptionDispatchInfo? Failure { get; set; }

        public void Dispose() => Done.Dispose();
    }
}
