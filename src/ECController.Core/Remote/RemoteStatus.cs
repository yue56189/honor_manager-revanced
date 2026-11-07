namespace ECController.Core.Remote;

public sealed class RemoteStatus
{
    public bool Connected { get; init; }

    public string ServerAddress { get; init; } = string.Empty;
}
