namespace CtrlSmart.Agent.Core.Credentials;

/// <summary>
/// The device's identity and secret from enrollment (ADR-0005). <see cref="ToString"/> is
/// overridden so the secret cannot reach a log through string formatting.
/// </summary>
/// <param name="DeviceId">The device id assigned by the server.</param>
/// <param name="DeviceSecret">The 32-byte secret, base64url. Never logged.</param>
public sealed record DeviceCredentials(Guid DeviceId, string DeviceSecret)
{
    /// <summary>The <c>Authorization</c> header value: <c>Bearer &lt;deviceId&gt;.&lt;secret&gt;</c>.</summary>
    public string AuthorizationHeaderValue => $"Bearer {DeviceId:D}.{DeviceSecret}";

    /// <inheritdoc />
    public override string ToString() => $"DeviceCredentials {{ DeviceId = {DeviceId:D}, DeviceSecret = [redacted] }}";
}
