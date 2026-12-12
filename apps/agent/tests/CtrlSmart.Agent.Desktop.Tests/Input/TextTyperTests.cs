using CtrlSmart.Agent.Desktop.Input;
using CtrlSmart.Agent.Desktop.Tests.Session;

namespace CtrlSmart.Agent.Desktop.Tests.Input;

public sealed class TextTyperTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Text_IsTypedInOrderInChunks()
    {
        var typed = new List<string>();
        var typer = new TextTyper(chunk => Record(typed, chunk), TimeSpan.Zero);
        var first = new string('x', TextTyper.ChunkLength + 3);

        Assert.True(typer.Enqueue(first));
        Assert.True(typer.Enqueue("yz"));
        await typer.Idle.WaitAsync(Wait.Timeout, Token);

        Assert.Equal([new string('x', TextTyper.ChunkLength), "xxx", "yz"], Snapshot(typed));
    }

    [Theory]
    [InlineData("a\r\nb", "a\nb")]
    [InlineData("a\rb", "a\nb")]
    [InlineData("a\n\r\nb", "a\n\nb")]
    public async Task LineBreaks_BecomeOneLineFeedEach(string text, string expected)
    {
        var typed = new List<string>();
        var typer = new TextTyper(chunk => Record(typed, chunk), TimeSpan.Zero);

        typer.Enqueue(text);
        await typer.Idle.WaitAsync(Wait.Timeout, Token);

        Assert.Equal([expected], Snapshot(typed));
    }

    [Fact]
    public async Task SurrogatePair_IsNeverSplitAcrossChunks()
    {
        var typed = new List<string>();
        var typer = new TextTyper(chunk => Record(typed, chunk), TimeSpan.Zero);
        var text = new string('a', TextTyper.ChunkLength - 1) + "😀b";

        typer.Enqueue(text);
        await typer.Idle.WaitAsync(Wait.Timeout, Token);

        Assert.Equal([new string('a', TextTyper.ChunkLength - 1), "😀b"], Snapshot(typed));
    }

    [Fact]
    public async Task ChunkRefused_DropsTheRest()
    {
        var typed = new List<string>();
        var typer = new TextTyper(chunk => Record(typed, chunk) && typed.Count < 2, TimeSpan.Zero);

        typer.Enqueue(new string('a', TextTyper.ChunkLength * 4));
        await typer.Idle.WaitAsync(Wait.Timeout, Token);

        Assert.Equal(2, Snapshot(typed).Count);
    }

    [Fact]
    public async Task Cancel_DropsWhatIsStillWaiting()
    {
        var typed = new List<string>();
        using var firstChunkStarted = new ManualResetEventSlim();
        using var mayContinue = new ManualResetEventSlim();
        var typer = new TextTyper(
            chunk =>
            {
                firstChunkStarted.Set();
                mayContinue.Wait(Wait.Timeout, Token);
                return Record(typed, chunk);
            },
            TimeSpan.Zero);

        typer.Enqueue(new string('a', TextTyper.ChunkLength * 3));
        Assert.True(firstChunkStarted.Wait(Wait.Timeout, Token));
        typer.Cancel();
        mayContinue.Set();
        await typer.Idle.WaitAsync(Wait.Timeout, Token);

        Assert.Single(Snapshot(typed));
    }

    [Fact]
    public async Task TooMuchWaiting_IsRefused()
    {
        using var mayContinue = new ManualResetEventSlim();
        var typer = new TextTyper(_ => mayContinue.Wait(Wait.Timeout, Token), TimeSpan.Zero);

        Assert.True(typer.Enqueue(new string('a', TextTyper.MaxPendingLength)));
        Assert.False(typer.Enqueue("b"));
        mayContinue.Set();
        await typer.Idle.WaitAsync(Wait.Timeout, Token);
        Assert.True(typer.Enqueue("c"));
    }

    private static bool Record(List<string> typed, string chunk)
    {
        lock (typed)
        {
            typed.Add(chunk);
        }

        return true;
    }

    private static List<string> Snapshot(List<string> typed)
    {
        lock (typed)
        {
            return [.. typed];
        }
    }
}
