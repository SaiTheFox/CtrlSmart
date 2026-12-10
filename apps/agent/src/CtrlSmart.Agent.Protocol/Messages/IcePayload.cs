using System.Text.Json.Serialization;

namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>
/// Payload of <c>signal.ice</c>. A null <paramref name="Candidate"/> marks the end of
/// candidates. All three fields are always written, even when null, because the wire
/// contract requires them (the context otherwise omits nulls).
/// </summary>
/// <param name="Candidate">The candidate line, or null for end of candidates.</param>
/// <param name="SdpMid">Media stream id the candidate belongs to.</param>
/// <param name="SdpMLineIndex">Index of the m-line the candidate belongs to.</param>
public sealed record IcePayload(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Candidate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SdpMid,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? SdpMLineIndex);
