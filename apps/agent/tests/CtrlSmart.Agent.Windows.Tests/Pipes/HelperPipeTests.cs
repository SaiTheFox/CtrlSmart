using System.IO.Pipes;
using CtrlSmart.Agent.Windows.Files;
using CtrlSmart.Agent.Windows.Pipes;

namespace CtrlSmart.Agent.Windows.Tests.Pipes;

public sealed class HelperPipeTests
{
    [Fact]
    public void NewName_IsUniquePerCallAndNamesTheSession()
    {
        var sessionId = Guid.NewGuid();

        var first = HelperPipe.NewName(sessionId);

        Assert.StartsWith($"ctrlsmart-{sessionId:D}-", first, StringComparison.Ordinal);
        Assert.NotEqual(first, HelperPipe.NewName(sessionId));
    }

    [Fact]
    public void CreateServer_NameAlreadyTaken_Throws()
    {
        var name = HelperPipe.NewName(Guid.NewGuid());
        using var squatter = new NamedPipeServerStream(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances);

        Assert.Throws<UnauthorizedAccessException>(() => HelperPipe.CreateServer(name, FileAccessPolicy.CurrentUserOnly));
    }

    [Fact]
    public async Task ClientProcessId_IsTheConnectingProcess()
    {
        var name = HelperPipe.NewName(Guid.NewGuid());
        await using var server = HelperPipe.CreateServer(name, FileAccessPolicy.CurrentUserOnly);
        await using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);

        await Task.WhenAll(
            server.WaitForConnectionAsync(TestContext.Current.CancellationToken),
            client.ConnectAsync(TestContext.Current.CancellationToken));

        Assert.Equal(Environment.ProcessId, HelperPipe.ClientProcessId(server));
    }
}
