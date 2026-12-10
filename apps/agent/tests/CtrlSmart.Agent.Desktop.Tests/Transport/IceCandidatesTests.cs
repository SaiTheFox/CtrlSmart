using CtrlSmart.Agent.Desktop.Transport;
using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Desktop.Tests.Transport;

public sealed class IceCandidatesTests
{
    [Theory]
    [InlineData("1 1 udp 2130706431 192.168.1.5 50000 typ host", "candidate:1 1 udp 2130706431 192.168.1.5 50000 typ host")]
    [InlineData("candidate:1 1 udp 2130706431 192.168.1.5 50000 typ host", "candidate:1 1 udp 2130706431 192.168.1.5 50000 typ host")]
    public void ToPayload_AlwaysHasTheCandidatePrefix(string line, string expected)
    {
        Assert.Equal(new IcePayload(expected, "0", 0), IceCandidates.ToPayload(line, "0", 0));
    }

    [Fact]
    public void FromPayload_Candidate_MapsEveryField()
    {
        var init = IceCandidates.FromPayload(new IcePayload("candidate:x", "0", 1));

        Assert.NotNull(init);
        Assert.Equal("candidate:x", init.candidate);
        Assert.Equal("0", init.sdpMid);
        Assert.Equal(1, init.sdpMLineIndex);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("candidate:x", -1)]
    [InlineData("candidate:x", 70000)]
    public void FromPayload_EndMarkerOrBadIndex_IsNull(string? candidate, int index)
    {
        Assert.Null(IceCandidates.FromPayload(new IcePayload(candidate, "0", index)));
    }

    [Fact]
    public void ToRtcIceServers_OneEntryPerUrlWithCredentials()
    {
        var servers = IceCandidates.ToRtcIceServers(
            [new IceServer(["stun:a", "turn:b"], "user", "secret"), new IceServer(["stun:c"])]);

        Assert.Equal(["stun:a", "turn:b", "stun:c"], servers.Select(server => server.urls));
        Assert.Equal("user", servers[1].username);
        Assert.Null(servers[2].credential);
    }
}
