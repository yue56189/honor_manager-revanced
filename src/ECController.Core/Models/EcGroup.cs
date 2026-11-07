namespace ECController.Core.Models;

public sealed class EcGroup
{
    public required string Name { get; init; }

    public List<EcMode> Modes { get; } = new();
}
