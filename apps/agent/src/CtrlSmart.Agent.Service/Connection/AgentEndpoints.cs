namespace CtrlSmart.Agent.Service.Connection;

/// <summary>The agent API URLs, derived from the configured server URL (docs/protocol.md).</summary>
internal static class AgentEndpoints
{
    /// <summary><c>POST /agent/v1/enroll</c>.</summary>
    public static Uri Enroll(Uri serverUrl) => Combine(serverUrl, "agent/v1/enroll");

    /// <summary><c>GET /agent/v1/connect</c> as a WebSocket URL (<c>wss</c>, or <c>ws</c> for local http).</summary>
    public static Uri Connect(Uri serverUrl)
    {
        var builder = new UriBuilder(Combine(serverUrl, "agent/v1/connect"))
        {
            Scheme = serverUrl.Scheme == Uri.UriSchemeHttps ? Uri.UriSchemeWss : Uri.UriSchemeWs,
        };
        return builder.Uri;
    }

    private static Uri Combine(Uri serverUrl, string relativePath)
    {
        var basePath = serverUrl.AbsolutePath.EndsWith('/') ? serverUrl.AbsolutePath : serverUrl.AbsolutePath + "/";
        return new Uri(new UriBuilder(serverUrl) { Path = basePath }.Uri, relativePath);
    }
}
