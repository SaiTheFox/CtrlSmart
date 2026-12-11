using System.Net;
using CtrlSmart.Agent.Core;
using CtrlSmart.Agent.Core.Credentials;
using CtrlSmart.Agent.Service.CommandLine;
using CtrlSmart.Agent.Service.Enrollment;
using CtrlSmart.Agent.Service.Hosting;

namespace CtrlSmart.Agent.Service.Tests.Enrollment;

public sealed class EnrollCommandRunnerTests : IDisposable
{
    private static readonly Uri ServerUrl = new("https://agent.example.com");
    private static readonly DeviceCredentials Existing = new(Guid.NewGuid(), "existing-secret");

    private readonly string _directory = Directory.CreateTempSubdirectory("ctrlsmart-enroll-").FullName;
    private readonly CountingHandler _server = new();

    [Fact]
    public async Task AlreadyEnrolled_FailsWithoutAskingTheServer()
    {
        var exitCode = await RunAsync(new EnrollCommand(ServerUrl, "token", Force: false));

        Assert.Equal(EnrollCommandRunner.ExitCodes.AlreadyEnrolled, exitCode);
        Assert.Equal(0, _server.Calls);
    }

    [Fact]
    public async Task AlreadyEnrolled_WithKeepExisting_SucceedsAndChangesNothing()
    {
        var exitCode = await RunAsync(new EnrollCommand(ServerUrl, "token", Force: false, KeepExisting: true));

        Assert.Equal(EnrollCommandRunner.ExitCodes.Enrolled, exitCode);
        Assert.Equal(0, _server.Calls);
        Assert.False(File.Exists(new AgentDataPaths(_directory).ConfigFile));
    }

    public void Dispose()
    {
        _server.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    private async Task<int> RunAsync(EnrollCommand command)
    {
        using var http = new HttpClient(_server, disposeHandler: false);
        var environment = new AgentEnvironment(new AgentDataPaths(_directory), IsDevMode: true, HelperPath: "unused.exe");
        var runner = new EnrollCommandRunner(
            environment, new StoredCredentials(Existing), new EnrollmentClient(http), new RecordingLogger<EnrollCommandRunner>());
        return await runner.RunAsync(command, CancellationToken.None);
    }

    private sealed class StoredCredentials(DeviceCredentials stored) : ICredentialStore
    {
        public DeviceCredentials? Load() => stored;

        public void Save(DeviceCredentials credentials) => throw new InvalidOperationException("Enrollment should not save.");
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }
}
