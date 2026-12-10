using System.Globalization;
using System.Net;
using CtrlSmart.Agent.Core;
using CtrlSmart.Agent.Protocol.Messages;
using Microsoft.Win32;

namespace CtrlSmart.Agent.Service.Identity;

/// <summary>Reads what the agent reports about the machine in enrollment and <c>agent.hello</c>.</summary>
internal static class DeviceIdentity
{
    private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    /// <summary>Windows 11 kept the "Windows 10" product name in the registry; builds from here on are 11.</summary>
    private const int FirstWindows11Build = 22000;

    /// <summary>Collects the identity of this machine.</summary>
    public static AgentHelloPayload Read()
    {
        var version = Environment.OSVersion.Version;
        using var key = Registry.LocalMachine.OpenSubKey(CurrentVersionKey);
        var productName = key?.GetValue("ProductName") as string ?? "Windows";
        var revision = key?.GetValue("UBR") is int ubr ? ubr : version.Revision;

        return new AgentHelloPayload(
            AgentVersion: AgentVersion.Current,
            Hostname: Dns.GetHostName(),
            OsName: CorrectProductName(productName, version.Build),
            OsVersion: string.Create(CultureInfo.InvariantCulture, $"{version.Major}.{version.Minor}"),
            OsBuild: string.Create(CultureInfo.InvariantCulture, $"{version.Build}.{Math.Max(revision, 0)}"));
    }

    /// <summary>Turns the registry's "Windows 10 Pro" into "Windows 11 Pro" on Windows 11 builds.</summary>
    internal static string CorrectProductName(string productName, int build)
    {
        const string Windows10 = "Windows 10";
        return build >= FirstWindows11Build && productName.StartsWith(Windows10, StringComparison.Ordinal)
            ? string.Concat("Windows 11", productName.AsSpan(Windows10.Length))
            : productName;
    }
}
