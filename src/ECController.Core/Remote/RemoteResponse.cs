namespace ECController.Core.Remote;

public sealed class RemoteResponse
{
    public bool Success { get; init; }

    public string Message { get; init; } = string.Empty;

    public string JsonPayload { get; init; } = string.Empty;
}
