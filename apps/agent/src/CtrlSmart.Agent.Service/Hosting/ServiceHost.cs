using CtrlSmart.Agent.Core.Configuration;
using CtrlSmart.Agent.Core.Credentials;
using CtrlSmart.Agent.Service.Connection;
using CtrlSmart.Agent.Service.Handlers;
using CtrlSmart.Agent.Service.Sessions;
using CtrlSmart.Agent.Windows.Credentials;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace CtrlSmart.Agent.Service.Hosting;

/// <summary>Builds and runs the long-lived agent host (the <c>run</c> command).</summary>
internal static class ServiceHost
{
    /// <summary>Runs until the SCM stops the service or Ctrl+C in a console.</summary>
    public static async Task RunAsync(string[] args, AgentEnvironment environment, AgentConfig config, ILogger logger)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            // A service starts in System32; resolve content next to the executable instead.
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Services.AddWindowsService(options => options.ServiceName = ServiceIdentity.Name);
        builder.Services.AddSerilog(logger);
        AddAgentServices(builder.Services, environment, config);

        using var host = builder.Build();
        await host.RunAsync().ConfigureAwait(false);
    }

    /// <summary>Registers everything the agent runs. Separate so tests can compose the same graph.</summary>
    internal static void AddAgentServices(IServiceCollection services, AgentEnvironment environment, AgentConfig config)
    {
        services.AddSingleton(environment);
        services.AddSingleton(config);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ICredentialStore>(
            new ProtectedCredentialStore(environment.Paths.CredentialsFile, environment.CredentialsPolicy));
        services.AddSingleton(new ReconnectPolicy(Random.Shared));
        services.AddSingleton<ServerChannel>();
        services.AddSingleton<IServerChannel>(provider => provider.GetRequiredService<ServerChannel>());
        services.AddSingleton<MessageDispatcher>();
        services.AddSingleton<IMessageHandler, ErrorMessageHandler>();
        services.AddSingleton<IHelperLauncher, WindowsHelperLauncher>();
        services.AddSingleton<SessionCommandRunner>();
        if (environment.IsDevMode)
        {
            services.AddSingleton<IMachineCommands, LoggedMachineCommands>();
        }
        else
        {
            services.AddSingleton<IMachineCommands, WindowsMachineCommands>();
        }

        services.AddSingleton<SessionCoordinator>();
        services.AddSingleton<IMessageHandler>(provider => provider.GetRequiredService<SessionCoordinator>());
        services.AddHostedService<AgentLifetimeService>();
        // Before the connection service: hosted services start in order, so the coordinator is
        // listening for disconnects before the first connection exists.
        services.AddHostedService(provider => provider.GetRequiredService<SessionCoordinator>());
        services.AddHostedService<ServerConnectionService>();
    }
}
