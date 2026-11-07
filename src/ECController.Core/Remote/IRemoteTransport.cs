namespace ECController.Core.Remote;

public interface IRemoteTransport
{
    bool IsEnabled { get; }

    RemoteStatus GetStatus();

    Task<RemoteResponse> SendAsync(RemoteCommand command, CancellationToken ct = default);
}
