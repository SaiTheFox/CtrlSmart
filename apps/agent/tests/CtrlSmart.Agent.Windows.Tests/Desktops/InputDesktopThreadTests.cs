using CtrlSmart.Agent.Windows.Desktops;

namespace CtrlSmart.Agent.Windows.Tests.Desktops;

public sealed class InputDesktopThreadTests : IDisposable
{
    private readonly InputDesktopThread _thread = new("Input desktop test");

    public void Dispose() => _thread.Dispose();

    [Fact]
    public void Invoke_ReturnsTheResultFromTheThread()
    {
        var name = _thread.Invoke(() => Thread.CurrentThread.Name);

        Assert.Equal("Input desktop test", name);
    }

    [Fact]
    public void Invoke_RunsEveryCallOnTheSameThreadInOrder()
    {
        var threads = new List<int>();

        for (var i = 0; i < 3; i++)
        {
            _thread.Invoke(() => threads.Add(Environment.CurrentManagedThreadId));
        }

        Assert.Single(threads.Distinct());
        Assert.NotEqual(Environment.CurrentManagedThreadId, threads[0]);
    }

    [Fact]
    public void Invoke_RethrowsTheWorksException()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => _thread.Invoke(() => throw new InvalidOperationException("boom")));

        Assert.Equal("boom", thrown.Message);
        Assert.Equal(2, _thread.Invoke(() => 2));
    }

    [Fact]
    public void Invoke_AfterDispose_Throws()
    {
        var thread = new InputDesktopThread("Disposed test");
        thread.Dispose();

        Assert.Throws<ObjectDisposedException>(() => thread.Invoke(() => { }));
    }
}
