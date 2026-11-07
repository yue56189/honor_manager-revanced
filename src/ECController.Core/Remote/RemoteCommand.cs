namespace ECController.Core.Remote;

public enum RemoteCommandType
{
    ListModes,
    ReadCurrent,
    ApplyMode,
    GetStatus,
    GetLogs
}

public sealed class RemoteCommand
{
    public RemoteCommandType Type { get; init; }

    public string Group { get; init; } = string.Empty;

    public string Mode { get; init; } = string.Empty;
}
