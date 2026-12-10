using CtrlSmart.Agent.Core;
using CtrlSmart.Agent.Core.Logging;
using CtrlSmart.Agent.Service;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;
using Serilog;

// The same executable runs as a Windows service (installed) or in a console (development).
// AddWindowsService only takes effect when the Service Control Manager started us.
var runningAsService = WindowsServiceHelpers.IsWindowsService();
using var logger = AgentLogging.CreateLogger(
    AgentPaths.LogsDirectory,
    "service",
    writeToConsole: !runningAsService);

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    // A service starts in System32; resolve content next to the executable instead.
    ContentRootPath = AppContext.BaseDirectory,
});
builder.Services.AddWindowsService(options => options.ServiceName = ServiceIdentity.Name);
builder.Services.AddSerilog(logger);
builder.Services.AddHostedService<AgentLifetimeService>();

using var host = builder.Build();
await host.RunAsync();
