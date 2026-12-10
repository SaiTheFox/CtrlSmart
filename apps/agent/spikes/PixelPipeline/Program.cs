// SPIKE (M1): prove DXGI capture -> H.264 (Media Foundation) -> SIPSorcery WebRTC -> browser.
// Run interactively as the signed-in user, then open http://localhost:8099/ in a browser.
// Throwaway: rewritten to the Â§11 standards in M3 and deleted at the end of M3.
using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PixelPipeline;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;

const int Port = 8099;
int fps = args.Length > 0 ? int.Parse(args[0], System.Globalization.CultureInfo.InvariantCulture) : 30;
int bitrate = args.Length > 1 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 8_000_000;

var listener = new HttpListener();
listener.Prefixes.Add($"http://localhost:{Port}/");
listener.Start();
Console.WriteLine($"Open http://localhost:{Port}/  (fps cap {fps}, bitrate {bitrate})");
var page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "index.html"));

while (true)
{
    var ctx = await listener.GetContextAsync();
    if (ctx.Request.IsWebSocketRequest)
    {
        var ws = (await ctx.AcceptWebSocketAsync(null)).WebSocket;
        _ = Task.Run(() => RunSession(ws, fps, bitrate));
    }
    else
    {
        var bytes = Encoding.UTF8.GetBytes(page);
        ctx.Response.ContentType = "text/html";
        await ctx.Response.OutputStream.WriteAsync(bytes);
        ctx.Response.Close();
    }
}

static async Task RunSession(WebSocket ws, int fps, int bitrate)
{
    var sendLock = new SemaphoreSlim(1);
    async Task Send(object msg)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(msg);
        await sendLock.WaitAsync();
        try { await ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
        finally { sendLock.Release(); }
    }

    var pc = new RTCPeerConnection(new RTCConfiguration
    {
        iceServers = [new RTCIceServer { urls = "stun:stun.cloudflare.com:3478" }],
    });
    var format = new VideoFormat(VideoCodecsEnum.H264, 96, 90000, "packetization-mode=1;profile-level-id=42e01f;level-asymmetry-allowed=1");
    pc.addTrack(new MediaStreamTrack(format, MediaStreamStatusEnum.SendOnly));

    var connected = new TaskCompletionSource();
    var closed = new CancellationTokenSource();
    var keyframeRequested = 0;
    pc.onicecandidate += c => _ = Send(new { type = "ice", candidate = c.ToString(), sdpMid = c.sdpMid, sdpMLineIndex = c.sdpMLineIndex });
    pc.onconnectionstatechange += s =>
    {
        Console.WriteLine($"Peer connection: {s}");
        if (s == RTCPeerConnectionState.connected) connected.TrySetResult();
        if (s is RTCPeerConnectionState.failed or RTCPeerConnectionState.closed or RTCPeerConnectionState.disconnected) closed.Cancel();
    };
    pc.OnReceiveReport += (_, _, report) =>
    {
        if (report.Feedback is { } fb && fb.Header.PacketType == RTCPReportTypesEnum.PSFB && fb.Header.PayloadFeedbackMessageType is PSFBFeedbackTypesEnum.PLI or PSFBFeedbackTypesEnum.FIR) Interlocked.Exchange(ref keyframeRequested, 1);
    };

    var offer = pc.createOffer(null);
    await pc.setLocalDescription(offer);
    await Send(new { type = "offer", sdp = offer.sdp });

    _ = Task.Run(async () =>
    {
        var buf = new byte[64 * 1024];
        while (ws.State == WebSocketState.Open)
        {
            var sb = new StringBuilder();
            WebSocketReceiveResult r;
            do { r = await ws.ReceiveAsync(buf, CancellationToken.None); sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count)); } while (!r.EndOfMessage);
            if (r.MessageType == WebSocketMessageType.Close) { closed.Cancel(); break; }
            var msg = JsonNode.Parse(sb.ToString())!;
            switch ((string?)msg["type"])
            {
                case "answer":
                    Console.WriteLine($"Answer: {pc.setRemoteDescription(new RTCSessionDescriptionInit { type = RTCSdpType.answer, sdp = (string)msg["sdp"]! })}");
                    break;
                case "ice" when msg["candidate"] is { } c && !string.IsNullOrEmpty((string?)c):
                    pc.addIceCandidate(new RTCIceCandidateInit { candidate = (string)c!, sdpMid = (string?)msg["sdpMid"], sdpMLineIndex = (ushort)(int)msg["sdpMLineIndex"]! });
                    break;
            }
        }
    });

    await Task.WhenAny(connected.Task, Task.Delay(TimeSpan.FromSeconds(30)));
    if (!connected.Task.IsCompleted) { Console.WriteLine("ICE/DTLS did not connect within 30 s"); pc.close(); return; }

    try { await StreamFrames(pc, fps, bitrate, Send, () => Interlocked.Exchange(ref keyframeRequested, 0) == 1, closed.Token); }
    catch (Exception ex) { Console.WriteLine(ex); }
    pc.close();
}

[System.Runtime.InteropServices.DllImport("kernel32.dll")]
static extern uint SetThreadExecutionState(uint flags);

static async Task StreamFrames(RTCPeerConnection pc, int fps, int bitrate, Func<object, Task> send, Func<bool> takeKeyframeRequest, CancellationToken ct)
{
    // ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED: a sleeping display produces no frames.
    SetThreadExecutionState(0x80000000 | 0x1 | 0x2);
    var synthetic = Environment.GetEnvironmentVariable("SPIKE_SYNTHETIC");
    using var real = synthetic is null ? new ScreenCapture() : null;
    var fake = synthetic is null ? null : new SyntheticSource(1920, 1080, synthetic);
    int width = real?.Width ?? fake!.Width, height = real?.Height ?? fake!.Height;
    Func<uint, Action<IntPtr, int>, bool> tryCapture = real is not null ? real.TryCapture : fake!.TryCapture;
    Console.WriteLine($"Source: {(synthetic is null ? "DXGI" : "synthetic " + synthetic)} {width}x{height}, {Environment.ProcessorCount} logical CPUs");
    var encoder = new H264Encoder(width, height, fps, bitrate);
    Console.WriteLine($"Encoder: {encoder.Name}");
    var clock = Stopwatch.StartNew();
    var epochAtStart = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    await send(new { type = "clock", epochMs = epochAtStart });
    var minInterval = TimeSpan.FromSeconds(1.0 / fps);
    var nextDue = TimeSpan.Zero;
    var process = Process.GetCurrentProcess();
    var cpuStart = process.TotalProcessorTime;
    var statsStart = clock.Elapsed;
    long frames = 0, bytes = 0;
    double convertMs = 0, encodeMs = 0;

    while (!ct.IsCancellationRequested)
    {
        var captured = false;
        tryCapture(100, (bgra, stride) =>
        {
            var now = clock.Elapsed;
            if (now < nextDue - (minInterval / 4)) return; // drop: over the fps cap (with jitter tolerance)
            nextDue = (now - nextDue > minInterval) ? now + minInterval : nextDue + minInterval;
            captured = true;
            if (takeKeyframeRequest()) Console.WriteLine("Keyframe requested by viewer (spike ignores: no ICodecAPI yet)");
            var t0 = clock.Elapsed;
            var output = encoder.Encode(now.Ticks, nv12 =>
            {
                unsafe { BgraToNv12.Convert(bgra, stride, width, height, (byte*)nv12); }
                convertMs += (clock.Elapsed - t0).TotalMilliseconds;
            });
            encodeMs += (clock.Elapsed - t0).TotalMilliseconds;
            var rtp = (uint)(now.Ticks * 90000 / TimeSpan.TicksPerSecond);
            foreach (var frame in output)
            {
                pc.SendVideoAt(rtp, frame);
                bytes += frame.Length;
            }
            frames++;
        });
        _ = captured;
        var elapsed = clock.Elapsed - statsStart;
        if (elapsed >= TimeSpan.FromSeconds(5))
        {
            process.Refresh();
            var cpu = (process.TotalProcessorTime - cpuStart).TotalMilliseconds / elapsed.TotalMilliseconds / Environment.ProcessorCount * 100;
            var line = $"fps {frames / elapsed.TotalSeconds:F1}  kbps {bytes * 8 / elapsed.TotalSeconds / 1000:F0}  cpu {cpu:F1}% of machine ({cpu * Environment.ProcessorCount / 4:F1}% of a 4-core)  convert {convertMs / Math.Max(frames, 1):F1}ms  convert+encode {encodeMs / Math.Max(frames, 1):F1}ms  ws {process.WorkingSet64 / 1048576} MB  dxgi images {ScreenCapture.Images} pointerOnly {ScreenCapture.PointerOnly} timeouts {ScreenCapture.Timeouts}";
            Console.WriteLine(line);
            await send(new { type = "agentStats", text = line });
            frames = 0; bytes = 0; convertMs = 0; encodeMs = 0; statsStart = clock.Elapsed; cpuStart = process.TotalProcessorTime;
        }
    }
    encoder.Dispose();
}
