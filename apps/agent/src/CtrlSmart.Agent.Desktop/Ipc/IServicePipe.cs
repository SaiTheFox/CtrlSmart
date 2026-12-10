namespace CtrlSmart.Agent.Desktop.Ipc;

/// <summary>The helper's end of the pipe to the service (brief §8.4).</summary>
internal interface IServicePipe
{
    /// <summary>Sends one message to the service.</summary>
    Task SendAsync(string frame, CancellationToken cancellationToken);

    /// <summary>The next message from the service, or null once the service has gone.</summary>
    Task<string?> ReceiveAsync(CancellationToken cancellationToken);
}
