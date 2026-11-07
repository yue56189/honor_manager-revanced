namespace ECController.Core.Remote;

public sealed class NullRemoteTransport : IRemoteTransport
{
    public bool IsEnabled => false;

    public RemoteStatus GetStatus()
    {
        return new RemoteStatus { Connected = false, ServerAddress = string.Empty };
    }

    public Task<RemoteResponse> SendAsync(RemoteCommand command, CancellationToken ct = default)
    {
        return Task.FromResult(new RemoteResponse
        {
            Success = false,
            Message = "远程控制尚未启用。"
        });
    }
}
