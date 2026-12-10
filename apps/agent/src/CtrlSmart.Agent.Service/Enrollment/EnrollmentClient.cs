using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CtrlSmart.Agent.Core.Credentials;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Api;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Connection;

namespace CtrlSmart.Agent.Service.Enrollment;

/// <summary>Calls <c>POST /agent/v1/enroll</c> (brief §3.1, steps 3–4).</summary>
/// <param name="http">The HTTP client; the caller owns it.</param>
internal sealed class EnrollmentClient(HttpClient http)
{
    /// <summary>Exchanges <paramref name="enrollmentToken"/> for device credentials.</summary>
    /// <exception cref="EnrollmentException">The server refused the token or could not be reached.</exception>
    public async Task<DeviceCredentials> EnrollAsync(
        Uri serverUrl,
        string enrollmentToken,
        AgentHelloPayload identity,
        CancellationToken cancellationToken)
    {
        var request = new EnrollRequest(
            enrollmentToken,
            identity.AgentVersion,
            identity.Hostname,
            identity.OsName,
            identity.OsVersion,
            identity.OsBuild);

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(
                AgentEndpoints.Enroll(serverUrl),
                request,
                ProtocolJsonContext.Default.EnrollRequest,
                cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new EnrollmentException($"Cannot reach {serverUrl}: {exception.Message}", exception);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new EnrollmentException("The enrollment token was refused: it is unknown, expired, revoked or used up.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new EnrollmentException($"Enrollment failed with HTTP {(int)response.StatusCode}.");
            }

            return await ReadCredentialsAsync(response, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<DeviceCredentials> ReadCredentialsAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync(
                ProtocolJsonContext.Default.EnrollResponse,
                cancellationToken).ConfigureAwait(false);
            return body is null || body.DeviceSecret.Length == 0
                ? throw new EnrollmentException("The server returned an empty enrollment response.")
                : new DeviceCredentials(body.DeviceId, body.DeviceSecret);
        }
        catch (JsonException exception)
        {
            throw new EnrollmentException("The server returned an invalid enrollment response.", exception);
        }
    }
}
