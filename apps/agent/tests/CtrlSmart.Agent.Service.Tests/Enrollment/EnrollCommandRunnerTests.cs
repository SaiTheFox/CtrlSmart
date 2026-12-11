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
    private const string TokenInName = "dG9rZW4taW4tdGhlLWZpbGUtbmFtZQ";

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

    [Fact]
    public async Task NoTokenGiven_UsesTheTokenInTheInstallerFileName()
    {
        var command = new EnrollCommand(
            ServerUrl, string.Empty, Force: false, KeepExisting: true, InstallerPath: $@"C:\Downloads\CtrlSmart.Agent-0.1.0-x64_{TokenInName}.msi");

        var exitCode = await RunAsync(command, existing: null);

        // The fake server refuses everything; what matters is which token it was sent.
        Assert.Equal(EnrollCommandRunner.ExitCodes.EnrollmentFailed, exitCode);
        Assert.Contains(TokenInName, Assert.Single(_server.Bodies), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoTokenAnywhere_FailsWithoutAskingTheServer()
    {
        var command = new EnrollCommand(
            ServerUrl, string.Empty, Force: false, KeepExisting: true, InstallerPath: @"C:\Downloads\CtrlSmart.Agent-0.1.0-x64.msi");

        var exitCode = await RunAsync(command, existing: null);

        Assert.Equal(EnrollCommandRunner.ExitCodes.NoToken, exitCode);
        Assert.Equal(0, _server.Calls);
    }

    public void Dispose()
    {
        _server.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    private Task<int> RunAsync(EnrollCommand command) => RunAsync(command, Existing);

    private async Task<int> RunAsync(EnrollCommand command, DeviceCredentials? existing)
    {
        using var http = new HttpClient(_server, disposeHandler: false);
        var environment = new AgentEnvironment(new AgentDataPaths(_directory), IsDevMode: true, HelperPath: "unused.exe");
        var runner = new EnrollCommandRunner(
            environment, new StoredCredentials(existing), new EnrollmentClient(http), new RecordingLogger<EnrollCommandRunner>());
        return await runner.RunAsync(command, CancellationToken.None);
    }

    private sealed class StoredCredentials(DeviceCredentials? stored) : ICredentialStore
    {
        public DeviceCredentials? Load() => stored;

        public void Save(DeviceCredentials credentials) => throw new InvalidOperationException("Enrollment should not save.");
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        public int Calls => Bodies.Count;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }
    }
}
